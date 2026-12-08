namespace EorProvider.Api.Infrastructure.Database.Entities;

/// <summary>An EOR provider listed in the comparison.</summary>
public sealed class Provider
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Website { get; set; }
    /// <summary>Monthly base price per employee, whole USD.</summary>
    public int BasePriceUsd { get; set; }
    public int CountriesCovered { get; set; }
}
