using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Infrastructure.Database;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Provider> Providers => Set<Provider>();
    public DbSet<ProviderService> ProviderServices => Set<ProviderService>();
    public DbSet<ProviderAlias> ProviderAliases => Set<ProviderAlias>();
    public DbSet<ProviderPrice> ProviderPrices => Set<ProviderPrice>();
    public DbSet<ProviderTerm> ProviderTerms => Set<ProviderTerm>();
    public DbSet<ProviderCountry> ProviderCountries => Set<ProviderCountry>();
    public DbSet<ProviderRating> ProviderRatings => Set<ProviderRating>();
    public DbSet<Source> Sources => Set<Source>();
    public DbSet<SourceItem> SourceItems => Set<SourceItem>();
    public DbSet<SourceItemVersion> SourceItemVersions => Set<SourceItemVersion>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Country>(country =>
        {
            country.HasKey(c => c.Code);
            country.Property(c => c.Code).HasMaxLength(FieldLengths.CountryCode);
            country.Property(c => c.Alpha3).HasMaxLength(FieldLengths.Alpha3);
            country.Property(c => c.Name).HasMaxLength(FieldLengths.CountryName);
            country.Property(c => c.Slug).HasMaxLength(FieldLengths.Slug);
            country.Property(c => c.Region).HasMaxLength(FieldLengths.Region);
            country.HasIndex(c => c.Slug).IsUnique();
            country.HasIndex(c => c.Alpha3).IsUnique();
            country.HasData(CountrySeed.All.Select(r =>
                new Country { Code = r.Code, Alpha3 = r.Alpha3, Name = r.Name, Slug = r.Slug, Region = r.Region }));
        });

        modelBuilder.Entity<Service>(service =>
        {
            service.Property(s => s.Slug).HasMaxLength(FieldLengths.Slug);
            service.Property(s => s.Name).HasMaxLength(FieldLengths.Name);
            service.HasIndex(s => s.Slug).IsUnique();
            service.HasData(ServiceSeed.All.Select(r =>
                new Service { Id = r.Id, Slug = r.Slug, Name = r.Name, SortOrder = r.SortOrder }));
        });

        modelBuilder.Entity<ProviderService>(link =>
        {
            link.HasKey(ps => new { ps.ProviderId, ps.ServiceId });
            link.HasIndex(ps => ps.ServiceId);
            link.HasOne(ps => ps.Service).WithMany().HasForeignKey(ps => ps.ServiceId).OnDelete(DeleteBehavior.Restrict);
            link.HasQueryFilter(ps => Providers.Any(p => p.Id == ps.ProviderId && p.IsVisible));
        });

        modelBuilder.Entity<Provider>(provider =>
        {
            provider.Property(p => p.Slug).HasMaxLength(FieldLengths.Slug);
            provider.Property(p => p.Name).HasMaxLength(FieldLengths.Name);
            provider.Property(p => p.Website).HasMaxLength(FieldLengths.Website);
            provider.Property(p => p.Description).HasMaxLength(FieldLengths.ProviderDescription);
            provider.Property(p => p.HeadquartersCountry).HasMaxLength(FieldLengths.CountryCode);
            provider.Property(p => p.EntityModel).HasConversion<string>().HasMaxLength(FieldLengths.Enum)
                .HasDefaultValue(EntityModel.Unknown);
            provider.HasOne(p => p.Headquarters).WithMany().HasForeignKey(p => p.HeadquartersCountry)
                .OnDelete(DeleteBehavior.Restrict);
            provider.HasIndex(p => p.Slug).IsUnique(); // SQLite allows many NULLs (pre-import rows)
            provider.HasIndex(p => p.Name).IsUnique();
            // Default true so existing rows stay visible; the sentinel is true as well, so an explicit false is still inserted.
            provider.Property(p => p.IsVisible).HasDefaultValue(true).HasSentinel(true);
            provider.HasQueryFilter(p => p.IsVisible);
            provider.HasMany(p => p.Aliases).WithOne().HasForeignKey(a => a.ProviderId).OnDelete(DeleteBehavior.Cascade);
            provider.HasMany(p => p.Prices).WithOne().HasForeignKey(f => f.ProviderId).OnDelete(DeleteBehavior.Cascade);
            provider.HasMany(p => p.Terms).WithOne().HasForeignKey(f => f.ProviderId).OnDelete(DeleteBehavior.Cascade);
            provider.HasMany(p => p.Countries).WithOne().HasForeignKey(f => f.ProviderId).OnDelete(DeleteBehavior.Cascade);
            provider.HasMany(p => p.Ratings).WithOne().HasForeignKey(f => f.ProviderId).OnDelete(DeleteBehavior.Cascade);
            provider.HasMany(p => p.Services).WithOne(ps => ps.Provider).HasForeignKey(ps => ps.ProviderId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProviderAlias>(alias =>
        {
            alias.Property(a => a.Alias).HasMaxLength(FieldLengths.Name);
            alias.HasIndex(a => a.Alias).IsUnique();
            alias.HasQueryFilter(a => Providers.Any(p => p.Id == a.ProviderId && p.IsVisible));
        });

        modelBuilder.Entity<Source>(source =>
        {
            source.Property(s => s.Key).HasMaxLength(FieldLengths.SourceKey);
            source.Property(s => s.Name).HasMaxLength(FieldLengths.Name);
            source.Property(s => s.BaseUrl).HasMaxLength(FieldLengths.Url);
            source.Property(s => s.Format).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            source.Property(s => s.Status).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            source.Property(s => s.License).HasMaxLength(FieldLengths.License);
            source.Property(s => s.Attribution).HasMaxLength(FieldLengths.Attribution);
            source.HasIndex(s => s.Key).IsUnique();
            source.HasMany(s => s.Items).WithOne(i => i.Source).HasForeignKey(i => i.SourceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SourceItem>(item =>
        {
            item.Property(i => i.Url).HasMaxLength(FieldLengths.Url);
            item.Property(i => i.ExternalId).HasMaxLength(FieldLengths.ExternalId);
            item.Property(i => i.Type).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            item.Property(i => i.ContentHash).HasMaxLength(FieldLengths.ContentHash);
            item.Property(i => i.State).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            item.Property(i => i.ETag).HasMaxLength(FieldLengths.ETag);
            item.HasIndex(i => new { i.SourceId, i.Url }).IsUnique();
            item.HasIndex(i => i.ProviderId);
            item.HasOne(i => i.Provider).WithMany().HasForeignKey(i => i.ProviderId).OnDelete(DeleteBehavior.SetNull);
            item.HasMany(i => i.Versions).WithOne(v => v.SourceItem).HasForeignKey(v => v.SourceItemId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SourceItemVersion>(version =>
        {
            version.Property(v => v.ContentHash).HasMaxLength(FieldLengths.ContentHash);
            version.HasIndex(v => new { v.SourceItemId, v.FetchedAt });
        });

        modelBuilder.Entity<ProviderPrice>(price =>
        {
            ConfigureFactSource(price);
            price.Property(p => p.Service).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            price.Property(p => p.Plan).HasMaxLength(FieldLengths.Plan);
            price.Property(p => p.CountryCode).HasMaxLength(FieldLengths.CountryCode);
            price.Property(p => p.Status).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            price.Property(p => p.Currency).HasMaxLength(FieldLengths.Currency);
            price.Property(p => p.Period).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            price.Property(p => p.Billing).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            price.Property(p => p.AsStated).HasMaxLength(FieldLengths.AsStated);
            price.HasOne(p => p.Country).WithMany().HasForeignKey(p => p.CountryCode).OnDelete(DeleteBehavior.Restrict);
            // Not unique: CountryCode and Plan are nullable and SQLite treats NULLs as distinct, so a unique index would not
            // enforce the natural key anyway; the import merge enforces it instead. This index only speeds up lookups.
            price.HasIndex(p => new { p.ProviderId, p.Service, p.CountryCode, p.Plan });
        });

        modelBuilder.Entity<ProviderTerm>(term =>
        {
            ConfigureFactSource(term);
            term.Property(t => t.Kind).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            term.Property(t => t.Status).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            term.Property(t => t.Text).HasMaxLength(FieldLengths.TermText);
            term.HasIndex(t => new { t.ProviderId, t.Kind }).IsUnique();
        });

        modelBuilder.Entity<ProviderCountry>(country =>
        {
            ConfigureFactSource(country);
            country.Property(c => c.CountryCode).HasMaxLength(FieldLengths.CountryCode);
            country.Property(c => c.Coverage).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            country.Property(c => c.LegalEntityName).HasMaxLength(FieldLengths.LegalEntityName);
            country.HasIndex(c => new { c.ProviderId, c.CountryCode }).IsUnique();
            country.HasOne(c => c.Country).WithMany().HasForeignKey(c => c.CountryCode).IsRequired()
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProviderRating>(rating =>
        {
            ConfigureFactSource(rating);
            rating.Property(r => r.Platform).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            rating.HasIndex(r => new { r.ProviderId, r.Platform }).IsUnique();
        });

        modelBuilder.Entity<ContactMessage>(message =>
        {
            message.Property(m => m.Name).HasMaxLength(FieldLengths.Name);
            message.Property(m => m.Email).HasMaxLength(FieldLengths.Email);
            message.Property(m => m.Company).HasMaxLength(FieldLengths.Company);
            message.Property(m => m.Topic).HasConversion<string>().HasMaxLength(FieldLengths.Enum);
            message.Property(m => m.Message).HasMaxLength(FieldLengths.ContactMessage);
            message.HasIndex(m => m.CreatedAt);
            // Deleting a provider keeps its messages (ProviderId becomes null).
            message.HasOne(m => m.Provider).WithMany().HasForeignKey(m => m.ProviderId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    /// <summary>
    /// Shared fact columns; deleting a source item keeps the fact (SourceItemId becomes null). Facts of hidden providers are
    /// filtered out like the provider itself (<see cref="Provider.IsVisible"/>).
    /// </summary>
    private void ConfigureFactSource<TFact>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TFact> fact)
        where TFact : class, IProviderFact
    {
        fact.Property(f => f.SourceUrl).HasMaxLength(FieldLengths.Url);
        fact.HasQueryFilter(f => Providers.Any(p => p.Id == f.ProviderId && p.IsVisible));
        fact.HasOne(typeof(SourceItem), nameof(ProviderPrice.SourceItem)).WithMany()
            .HasForeignKey(nameof(IProviderFact.SourceItemId)).OnDelete(DeleteBehavior.SetNull);
    }
}
