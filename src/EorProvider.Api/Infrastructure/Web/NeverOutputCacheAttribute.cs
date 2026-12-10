namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Marks a page model whose responses must never be output-cached, e.g. pages with a form (the per-user antiforgery token
/// must not be shared). <see cref="WebSetup.NeverCacheMarkedPages"/> removes the site-wide cache policy from marked pages;
/// every admin page gets the marker from <see cref="AdminSetup"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class NeverOutputCacheAttribute : Attribute
{
}
