using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Import.UpsertSourceItem;

/// <summary>
/// Upserts one source item and merges its provider payload, in one transaction. Expects a normalized request. Every query on
/// providers, aliases, services and facts ignores the visibility filters, so a hidden provider is matched (never duplicated)
/// and stays hidden: the import never changes <see cref="Provider.IsVisible"/>.
/// </summary>
public static class UpsertSourceItemHandler
{
    public static async Task<UpsertSourceItemResponse> HandleAsync(
        AppDbContext db,
        UpsertSourceItemRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(request);
        var sourceRequest = request.Source ?? throw new ArgumentException("Source is required.", nameof(request));
        var payload = request.Provider ?? throw new ArgumentException("Provider is required.", nameof(request));
        var url = request.Url ?? throw new ArgumentException("Url is required.", nameof(request));
        var content = ContentHasher.Compute(payload);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // 1. Source by key.
        var source = await db.Sources.SingleOrDefaultAsync(s => s.Key == sourceRequest.Key, cancellationToken);
        if (source is null)
        {
            source = new Source { Key = sourceRequest.Key!, Name = sourceRequest.Name!, BaseUrl = sourceRequest.BaseUrl! };
            db.Sources.Add(source);
        }

        source.Name = sourceRequest.Name!;
        source.BaseUrl = sourceRequest.BaseUrl!;
        source.Format = Enum.Parse<SourceFormat>(sourceRequest.Format!);
        source.License = sourceRequest.License;
        source.LastImportedAt = now;

        // 2. Item by (source, url); same hash → unchanged: no new version, but provider and facts are still merged
        //    (a fact another source took over and later dropped is restored; a deleted provider is re-linked).
        var item = source.Id == 0
            ? null
            : await db.SourceItems.SingleOrDefaultAsync(i => i.SourceId == source.Id && i.Url == url, cancellationToken);

        // 3. New version unless unchanged.
        string status;
        if (item is null)
        {
            item = new SourceItem { Source = source, Url = url, ContentHash = content.Hash, FirstSeenAt = now };
            db.SourceItems.Add(item);
            status = UpsertStatus.Created;
        }
        else
        {
            status = item.ContentHash == content.Hash ? UpsertStatus.Unchanged : UpsertStatus.Changed;
            item.ContentHash = content.Hash;
        }

        item.ExternalId = request.ExternalId;
        item.Type = Enum.Parse<SourceItemType>(request.Type!);
        item.State = SourceItemState.Active;
        item.LastFetchedAt = now;
        if (status != UpsertStatus.Unchanged)
        {
            item.LastChangedAt = now;
            item.Versions.Add(new SourceItemVersion { ContentHash = content.Hash, Payload = content.Json, FetchedAt = now });
        }

        // 4. Match or create the provider; record missing aliases.
        var name = payload.Name!;
        var aliases = new[] { name }.Concat(payload.Aliases ?? []).Select(AliasNormalizer.Normalize).Distinct().ToList();
        var provider = await MatchProviderAsync(db, item.ProviderId, AliasNormalizer.Normalize(name), aliases, cancellationToken);
        if (provider is null)
        {
            provider = new Provider { Name = name, Slug = await UniqueSlugAsync(db, name, cancellationToken) };
            db.Providers.Add(provider);
        }

        item.Provider = provider;
        var knownAliases = await db.ProviderAliases.IgnoreQueryFilters()
            .Where(a => aliases.Contains(a.Alias))
            .Select(a => a.Alias)
            .ToListAsync(cancellationToken);
        foreach (var alias in aliases.Except(knownAliases))
        {
            provider.Aliases.Add(new ProviderAlias { Alias = alias }); // aliases owned by another provider are left alone
        }

        // 5. Scalars: first value wins; services are merged.
        provider.Slug ??= await UniqueSlugAsync(db, name, cancellationToken);
        if (string.IsNullOrEmpty(provider.Website))
        {
            provider.Website = payload.Website ?? provider.Website;
        }

        provider.FoundedYear ??= payload.FoundedYear;
        provider.HeadquartersCountry ??= payload.HeadquartersCountry;
        if (provider.EntityModel == EntityModel.Unknown && payload.EntityModel is not null)
        {
            provider.EntityModel = Enum.Parse<EntityModel>(payload.EntityModel);
        }

        var serviceSlugs = payload.Services ?? [];
        if (serviceSlugs.Count > 0)
        {
            var serviceIds = await db.Services
                .Where(s => serviceSlugs.Contains(s.Slug))
                .Select(s => s.Id)
                .ToListAsync(cancellationToken);
            var existingIds = provider.Id == 0
                ? []
                : await db.ProviderServices.IgnoreQueryFilters()
                    .Where(ps => ps.ProviderId == provider.Id)
                    .Select(ps => ps.ServiceId)
                    .ToListAsync(cancellationToken);
            foreach (var serviceId in serviceIds.Except(existingIds))
            {
                provider.Services.Add(new ProviderService { ServiceId = serviceId }); // merged: never removes a service
            }
        }

        // The latest import's claim wins; without one, step 8 may fill it from the country rows.
        if (payload.CountriesCovered is not null)
        {
            provider.CountriesCovered = payload.CountriesCovered;
        }

        provider.OwnedEntities ??= payload.OwnedEntities;

        await db.SaveChangesAsync(cancellationToken); // assigns provider and item ids for the facts

        // 6. Facts by natural key.
        await MergeFactsAsync(db.ProviderPrices, provider.Id, item.Id,
            (payload.Prices ?? []).Select(ToEntity), p => (p.Service, p.CountryCode, p.Plan), CopyPrice, cancellationToken);
        await MergeFactsAsync(db.ProviderTerms, provider.Id, item.Id,
            (payload.Terms ?? []).Select(ToEntity), t => t.Kind, CopyTerm, cancellationToken);
        await MergeFactsAsync(db.ProviderCountries, provider.Id, item.Id,
            (payload.Countries ?? []).Select(ToEntity), c => c.CountryCode, CopyCountry, cancellationToken);
        await MergeFactsAsync(db.ProviderRatings, provider.Id, item.Id,
            (payload.Ratings ?? []).Select(ToEntity), r => r.Platform, CopyRating, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // 7. Country prices that only repeat a global price add nothing; drop the imported ones (any source, any order).
        await CollapseCountryPricesAsync(db, provider.Id, cancellationToken);

        // 8. Denormalized values.
        var lowestUsdMinor = await db.ProviderPrices.IgnoreQueryFilters()
            .Where(p => p.ProviderId == provider.Id
                && p.Service == ServiceKind.Eor
                && p.Status == PriceStatus.Published
                && p.Period == PricePeriod.PerEmployeeMonth
                && p.CountryCode == null)
            .Select(p => p.AmountUsdMinor ?? (p.Currency == "USD" ? p.AmountMinor : null))
            .MinAsync(cancellationToken);
        // Keep a hand-entered price when no imported row can replace it.
        if (lowestUsdMinor is { } minor)
        {
            provider.BasePriceUsd = (int)Math.Min(int.MaxValue, Math.Ceiling(minor / 100m));
        }

        // Only a gap is filled from the rows: a claimed number (often larger than the listed countries) is kept.
        if (provider.CountriesCovered is null)
        {
            var countries = await db.ProviderCountries.IgnoreQueryFilters().CountAsync(c => c.ProviderId == provider.Id, cancellationToken);
            provider.CountriesCovered = countries > 0 ? countries : null;
        }

        if (status != UpsertStatus.Unchanged)
        {
            provider.UpdatedAt = now; // public "data updated" date and sitemap lastmod: only real changes move it
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new UpsertSourceItemResponse(item.Id, provider.Id, content.Hash, status);
    }

    /// <summary>
    /// Deletes the provider's imported per-country prices that equal one of its global prices on service, plan, status,
    /// amount, currency and period. Hand-entered rows are never deleted.
    /// </summary>
    private static async Task CollapseCountryPricesAsync(AppDbContext db, int providerId, CancellationToken cancellationToken)
    {
        var prices = await db.ProviderPrices.IgnoreQueryFilters().Where(p => p.ProviderId == providerId).ToListAsync(cancellationToken);
        var global = prices
            .Where(p => p.CountryCode is null)
            .Select(p => (p.Service, p.Plan, p.Status, p.AmountMinor, p.Currency, p.Period))
            .ToHashSet();
        var redundant = prices
            .Where(p => p.CountryCode is not null
                && p.SourceItemId is not null
                && global.Contains((p.Service, p.Plan, p.Status, p.AmountMinor, p.Currency, p.Period)))
            .ToList();
        if (redundant.Count > 0)
        {
            db.ProviderPrices.RemoveRange(redundant);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>The item's provider, else one whose alias matches (the name's alias first), else one with the same name entered by hand.</summary>
    private static async Task<Provider?> MatchProviderAsync(
        AppDbContext db, int? itemProviderId, string normalizedName, List<string> aliases, CancellationToken cancellationToken)
    {
        if (itemProviderId is { } id && await FindProviderAsync(db, id, cancellationToken) is { } existing)
        {
            return existing;
        }

        var matches = await db.ProviderAliases.IgnoreQueryFilters()
            .Where(a => aliases.Contains(a.Alias))
            .OrderBy(a => a.ProviderId)
            .ToListAsync(cancellationToken);
        var match = matches.Find(a => a.Alias == normalizedName) ?? matches.FirstOrDefault();
        if (match is not null)
        {
            return await FindProviderAsync(db, match.ProviderId, cancellationToken);
        }

        // Providers entered before imports existed have no aliases.
#pragma warning disable CA1304, CA1311, CA1862 // ToLower() is translated to SQLite lower(); culture does not apply.
        return await db.Providers.IgnoreQueryFilters()
            .Where(p => aliases.Contains(p.Name.ToLower()))
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(cancellationToken);
#pragma warning restore CA1304, CA1311, CA1862
    }

    /// <summary>Like <c>FindAsync</c>, but also finds hidden providers (a tracked instance is returned as is).</summary>
    private static Task<Provider?> FindProviderAsync(AppDbContext db, int id, CancellationToken cancellationToken) =>
        db.Providers.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    private static async Task<string> UniqueSlugAsync(AppDbContext db, string name, CancellationToken cancellationToken)
    {
        var slug = AliasNormalizer.Slugify(name);
        if (slug.Length == 0)
        {
            slug = "provider";
        }

        slug = slug[..Math.Min(slug.Length, FieldLengths.Slug - 10)].TrimEnd('-');
        var prefix = slug + "-";
        var taken = await db.Providers.IgnoreQueryFilters()
            .Where(p => p.Slug == slug || (p.Slug != null && p.Slug.StartsWith(prefix)))
            .Select(p => p.Slug!)
            .ToListAsync(cancellationToken);

        var candidate = slug;
        for (var n = 2; taken.Contains(candidate); n++)
        {
            candidate = $"{slug}-{n}";
        }

        return candidate;
    }

    /// <summary>
    /// Per natural key: insert if missing; overwrite a row from this item, or from another import when the incoming
    /// <c>verifiedOn</c> is the same or newer (missing = oldest); never touch hand-entered rows (<c>SourceItemId</c> null).
    /// Rows from this item whose key is no longer in the payload are deleted.
    /// </summary>
    private static async Task MergeFactsAsync<TFact, TKey>(
        DbSet<TFact> facts,
        int providerId,
        int sourceItemId,
        IEnumerable<TFact> incoming,
        Func<TFact, TKey> naturalKey,
        Action<TFact, TFact> copyValues,
        CancellationToken cancellationToken)
        where TFact : class, IProviderFact
    {
        var existing = await facts.IgnoreQueryFilters().Where(f => f.ProviderId == providerId).ToListAsync(cancellationToken);
        var comparer = EqualityComparer<TKey>.Default;
        var incomingKeys = new List<TKey>();

        foreach (var fact in incoming)
        {
            var key = naturalKey(fact);
            incomingKeys.Add(key);
            var sameKey = existing.FindAll(e => comparer.Equals(naturalKey(e), key));

            var target = sameKey.Find(e => e.SourceItemId == sourceItemId);
            if (target is null)
            {
                if (sameKey.Exists(e => e.SourceItemId is null))
                {
                    continue; // entered by hand: never overwritten
                }

                target = sameKey.FirstOrDefault();
                if (target is not null && (fact.VerifiedOn ?? DateOnly.MinValue) < (target.VerifiedOn ?? DateOnly.MinValue))
                {
                    continue; // another import has newer data
                }
            }

            if (target is null)
            {
                fact.ProviderId = providerId;
                fact.SourceItemId = sourceItemId;
                facts.Add(fact);
                continue;
            }

            copyValues(fact, target);
            target.SourceUrl = fact.SourceUrl;
            target.VerifiedOn = fact.VerifiedOn;
            target.SourceItemId = sourceItemId;
        }

        facts.RemoveRange(existing.Where(e =>
            e.SourceItemId == sourceItemId && !incomingKeys.Exists(k => comparer.Equals(k, naturalKey(e)))));
    }

    private static ProviderPrice ToEntity(PriceRequest price) => new()
    {
        Service = Enum.Parse<ServiceKind>(price.Service!),
        Plan = price.Plan,
        CountryCode = price.CountryCode,
        Status = Enum.Parse<PriceStatus>(price.Status!),
        AmountMinor = price.AmountMinor,
        Currency = price.Currency,
        AmountUsdMinor = price.AmountUsdMinor,
        Period = Enum.Parse<PricePeriod>(price.Period!),
        Billing = Enum.Parse<BillingCycle>(price.Billing!),
        IsStartingPrice = price.IsStartingPrice,
        AsStated = price.AsStated,
        SourceUrl = price.SourceUrl,
        VerifiedOn = price.VerifiedOn,
    };

    private static ProviderTerm ToEntity(TermRequest term) => new()
    {
        Kind = Enum.Parse<TermKind>(term.Kind!),
        Status = Enum.Parse<TermStatus>(term.Status!),
        Text = term.Text,
        SourceUrl = term.SourceUrl,
        VerifiedOn = term.VerifiedOn,
    };

    private static ProviderCountry ToEntity(CountryRequest country) => new()
    {
        CountryCode = country.CountryCode!,
        Coverage = Enum.Parse<CountryCoverage>(country.Coverage!),
        LegalEntityName = country.LegalEntityName,
        SourceUrl = country.SourceUrl,
        VerifiedOn = country.VerifiedOn,
    };

    private static ProviderRating ToEntity(RatingRequest rating) => new()
    {
        Platform = Enum.Parse<RatingPlatform>(rating.Platform!),
        Score = rating.Score!.Value,
        Scale = rating.Scale ?? 5,
        ReviewCount = rating.ReviewCount ?? 0,
        SourceUrl = rating.SourceUrl,
        VerifiedOn = rating.VerifiedOn,
    };

    private static void CopyPrice(ProviderPrice from, ProviderPrice to)
    {
        to.Status = from.Status;
        to.AmountMinor = from.AmountMinor;
        to.Currency = from.Currency;
        to.AmountUsdMinor = from.AmountUsdMinor;
        to.Period = from.Period;
        to.Billing = from.Billing;
        to.IsStartingPrice = from.IsStartingPrice;
        to.AsStated = from.AsStated;
    }

    private static void CopyTerm(ProviderTerm from, ProviderTerm to)
    {
        to.Status = from.Status;
        to.Text = from.Text;
    }

    private static void CopyCountry(ProviderCountry from, ProviderCountry to)
    {
        to.Coverage = from.Coverage;
        to.LegalEntityName = from.LegalEntityName;
    }

    private static void CopyRating(ProviderRating from, ProviderRating to)
    {
        to.Score = from.Score;
        to.Scale = from.Scale;
        to.ReviewCount = from.ReviewCount;
    }
}
