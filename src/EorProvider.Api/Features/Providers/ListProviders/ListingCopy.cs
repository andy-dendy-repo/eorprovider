using System.Globalization;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>A provider with a published country count, for the "most countries" answer.</summary>
public sealed record CoverageLeader(string Name, string? Slug, int CountriesCovered);

/// <summary>One question and its plain-text answer; the page shows it and the FAQPage JSON-LD repeats it verbatim.</summary>
/// <param name="CoverageLeaders">Set for the "most countries" question: the page renders these names as links with the same text.</param>
public sealed record ListingFaq(string Question, string Answer, IReadOnlyList<CoverageLeader>? CoverageLeaders = null);

/// <summary>Pure, data-driven copy for the listing page (lead, description, FAQ). No I/O.</summary>
public static class ListingCopy
{
    public const string CostQuestion = "How much does an Employer of Record cost?";
    public const string CoverageQuestion = "Which EOR providers cover the most countries?";
    public const string WhatIsQuestion = "What is an Employer of Record?";

    /// <summary>Text before the linked provider list in the coverage answer.</summary>
    public const string CoverageAnswerPrefix = "Most countries covered, as published by the providers: ";

    public const string WhatIsAnswer =
        "An Employer of Record (EOR) is a company that legally employs workers in a country on behalf of another company, " +
        "running local payroll, taxes, benefits and employment contracts while the client directs the day-to-day work.";

    /// <summary>Answer-first lead: count, median published price and data date.</summary>
    public static string Lead(SiteStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        if (stats.ProviderCount == 0)
        {
            return "No EOR providers are listed yet.";
        }

        var lead = $"{Providers(stats.ProviderCount)} compared on published price, country coverage and entity model.";
        if (stats.MedianPriceUsd is { } median)
        {
            lead += $" Median published price {Display.Usd(median)} per employee per month " +
                $"(from {stats.PricedCount} {(stats.PricedCount == 1 ? "provider that publishes" : "providers that publish")} a price).";
        }

        if (stats.LastUpdated is { } updated)
        {
            lead += $" Data updated {Display.Date(updated)}.";
        }

        return lead;
    }

    /// <summary>Meta description (at most 160 characters).</summary>
    public static string Description(SiteStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        var subject = stats.ProviderCount == 0
            ? "Compare Employer of Record (EOR) providers"
            : $"Compare {stats.ProviderCount.ToString(CultureInfo.InvariantCulture)} Employer of Record (EOR) providers";
        var tail = stats.MedianPriceUsd is { } median
            ? $" Median published price: {Display.Usd(median)}/employee/month."
            : " Every figure is sourced and dated.";
        return subject + " on published price, country coverage and entity model." + tail;
    }

    /// <summary>Page title, e.g. "412 EOR providers compared: price and coverage | EOR Provider".</summary>
    public static string Title(int providerCount) =>
        (providerCount > 0 ? $"{providerCount.ToString(CultureInfo.InvariantCulture)} " : string.Empty) +
        "EOR providers compared: price and coverage | " + SiteSettings.SiteName;

    /// <summary>Questions answerable from the data; "What is an EOR" is always included.</summary>
    public static IReadOnlyList<ListingFaq> Faq(SiteStats stats, IReadOnlyList<CoverageLeader> coverageLeaders)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(coverageLeaders);
        var faq = new List<ListingFaq>();

        if (stats is { MedianPriceUsd: { } median, MinPriceUsd: { } min, MaxPriceUsd: { } max })
        {
            var across = stats.PricedCount == 1
                ? "Across 1 provider that publishes an EOR price"
                : $"Across {stats.PricedCount} providers that publish an EOR price";
            var date = stats.LastUpdated is { } updated ? $" (data updated {Display.Date(updated)})" : string.Empty;
            faq.Add(new ListingFaq(
                CostQuestion,
                $"{across}, the median is {Display.Usd(median)} per employee per month, ranging from {Display.Usd(min)} to {Display.Usd(max)}{date}."));
        }

        if (coverageLeaders.Count > 0)
        {
            faq.Add(new ListingFaq(CoverageQuestion, CoverageAnswer(coverageLeaders), coverageLeaders));
        }

        faq.Add(new ListingFaq(WhatIsQuestion, WhatIsAnswer));
        return faq;
    }

    /// <summary>"Most countries covered, ...: A (150 countries), B (120 countries) and C (100 countries)."</summary>
    public static string CoverageAnswer(IReadOnlyList<CoverageLeader> leaders)
    {
        ArgumentNullException.ThrowIfNull(leaders);
        var text = CoverageAnswerPrefix;
        for (var i = 0; i < leaders.Count; i++)
        {
            text += Separator(i, leaders.Count) + leaders[i].Name + CoverageCount(leaders[i]);
        }

        return text + ".";
    }

    /// <summary>Text before item <paramref name="index"/> in "A, B and C".</summary>
    public static string Separator(int index, int count) =>
        index == 0 ? string.Empty : index == count - 1 ? " and " : ", ";

    /// <summary>" (150 countries)".</summary>
    public static string CoverageCount(CoverageLeader leader)
    {
        ArgumentNullException.ThrowIfNull(leader);
        return $" ({leader.CountriesCovered.ToString(CultureInfo.InvariantCulture)} {(leader.CountriesCovered == 1 ? "country" : "countries")})";
    }

    private static string Providers(int count) =>
        count == 1 ? "1 EOR provider" : $"{count.ToString(CultureInfo.InvariantCulture)} EOR providers";
}
