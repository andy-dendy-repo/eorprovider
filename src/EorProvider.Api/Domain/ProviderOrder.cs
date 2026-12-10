namespace EorProvider.Api.Domain;

/// <summary>The one order of every provider list, public and admin, shared so they all agree.</summary>
public static class ProviderOrder
{
    /// <summary>
    /// The editors' order: <see cref="Provider.SortOrder"/> ascending (set in the admin; null last), then name, then id.
    /// Not user-selectable; providers cannot pay for placement.
    /// </summary>
    public static IOrderedQueryable<Provider> InEditorsOrder(this IQueryable<Provider> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        return providers
            .OrderBy(p => p.SortOrder == null)
            .ThenBy(p => p.SortOrder)
            .ThenBy(p => p.Name)
            .ThenBy(p => p.Id);
    }
}
