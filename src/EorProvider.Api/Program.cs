using EorProvider.Api.Features.Admin.DeleteProvider;
using EorProvider.Api.Features.Admin.EditProvider;
using EorProvider.Api.Features.Admin.ListProviders;
using EorProvider.Api.Features.Admin.ProviderAliases;
using EorProvider.Api.Features.Admin.ProviderCountries;
using EorProvider.Api.Features.Admin.ProviderPrices;
using EorProvider.Api.Features.Admin.ProviderRatings;
using EorProvider.Api.Features.Admin.ProviderServices;
using EorProvider.Api.Features.Admin.ProviderTerms;
using EorProvider.Api.Features.Admin.ProviderVisibility;
using EorProvider.Api.Features.Import.UpsertSourceItem;
using EorProvider.Api.Features.Providers.GetProvider;
using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Features.Seo.AiCatalog;
using EorProvider.Api.Features.Seo.LlmsTxt;
using EorProvider.Api.Features.Seo.Robots;
using EorProvider.Api.Features.Seo.ServerCard;
using EorProvider.Api.Features.Seo.Sitemap;
using EorProvider.Api.Features.Site.Dataset;
using EorProvider.Api.Features.Site.Developers;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.OpenApi;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDatabase(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddApiDocs();
builder.Services.AddSiteWeb(builder.Configuration);
builder.Services.AddSiteRateLimiting(builder.Configuration);
builder.Services.AddAdmin(builder.Configuration);
builder.Services.AddSiteMcp(builder.Configuration);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

var app = builder.Build();

await app.Services.MigrateDatabaseAsync();

app.UseForwardedHeaders();
app.UseSiteStatusCodePages();
app.UseSiteStaticFiles();
app.UseRouting();
app.UseMcpRequestSizeLimit(); // /mcp and /api/admin/mcp bodies capped at 64 KB
app.UseRateLimiter(); // after UseRouting; only the public API (PublicApiPolicy), admin login POSTs (AdminLoginPolicy) and contact form POSTs (ContactPolicy) are limited
app.UseImportKey(); // access key (X-Import-Key or Authorization: Bearer) for the import, /api/admin (API and MCP) and the admin OpenAPI document; before any body is read
app.UseAuthentication(); // admin cookie (scoped to /{Admin:Path}); public pages see an anonymous user
app.UseAuthorization(); // only the admin pages require a user
app.UseOutputCache(); // after UseRouting; only endpoints with CacheOutput(SiteCache.PagesPolicy) are cached (not [NeverOutputCache] pages)

app.MapHealthChecks("/health");
app.MapApiDocs();
app.MapListProviders();
app.MapProvidersIndexRedirect();
app.MapGetProvider();
app.MapUpsertSourceItem();
// Admin API (/api/admin/providers, X-Import-Key): one small endpoint set per resource, sharing handlers with the admin pages.
app.MapAdminListProviders();
app.MapEditProvider();
app.MapDeleteProvider();
app.MapProviderVisibility();
app.MapProviderServices();
app.MapProviderPrices();
app.MapProviderCountries();
app.MapProviderTerms();
app.MapProviderRatings();
app.MapProviderAliases();
app.MapRobots();
app.MapSitemap();
app.MapLlmsTxt();
app.MapDatasetDownloads();
app.MapSiteMcp(); // POST /mcp (public tools, rate limited like the API) and POST /api/admin/mcp (admin tools, access key); never output-cached
app.MapMcpBrowserRedirect();
app.MapServerCard();
app.MapAiCatalog();
app.MapRazorPages()
    .CacheOutput(SiteCache.PagesPolicy)
    .Finally(WebSetup.NeverCacheMarkedPages); // pages marked [NeverOutputCache] (admin pages, contact form) are never output-cached

await app.RunAsync();
