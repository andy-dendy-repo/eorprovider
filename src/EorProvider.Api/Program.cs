using EorProvider.Api.Features.Import.UpsertSourceItem;
using EorProvider.Api.Features.Providers.GetProvider;
using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Features.Seo.LlmsTxt;
using EorProvider.Api.Features.Seo.Robots;
using EorProvider.Api.Features.Seo.Sitemap;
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
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

var app = builder.Build();

await app.Services.MigrateDatabaseAsync();

app.UseForwardedHeaders();
app.UseSiteStatusCodePages();
app.UseSiteStaticFiles();
app.UseRouting();
app.UseRateLimiter(); // after UseRouting; only endpoints with RequireRateLimiting(SiteRateLimits.PublicApiPolicy) are limited
app.UseOutputCache(); // after UseRouting; only endpoints with CacheOutput(SiteCache.PagesPolicy) are cached

app.MapHealthChecks("/health");
app.MapApiDocs();
app.MapListProviders();
app.MapProvidersIndexRedirect();
app.MapGetProvider();
app.MapUpsertSourceItem();
app.MapRobots();
app.MapSitemap();
app.MapLlmsTxt();
app.MapRazorPages().CacheOutput(SiteCache.PagesPolicy);

await app.RunAsync();
