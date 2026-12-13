namespace EorProvider.Api.Infrastructure.Database;

/// <summary>Maximum string lengths configured in <see cref="AppDbContext"/>; validators use the same values.</summary>
public static class FieldLengths
{
    public const int Name = 200;
    public const int Slug = 200;
    public const int Url = 1000;
    public const int Website = 500;
    public const int ProviderDescription = 2000;
    public const int SourceKey = 50;
    public const int License = 100;
    public const int Attribution = 500;
    public const int ExternalId = 200;
    public const int ContentHash = 64;
    public const int ETag = 200;
    public const int Enum = 50;
    public const int CountryCode = 2;
    public const int Alpha3 = 3;
    public const int CountryName = 100;
    public const int Region = 50;
    public const int Currency = 3;
    public const int Plan = 100;
    public const int AsStated = 500;
    public const int TermText = 1000;
    public const int LegalEntityName = 300;
    public const int Email = 254;
    public const int Company = 200;
    public const int ContactMessage = 5000;
}
