using EorProvider.Api.Features.Import.UpsertSourceItem;
using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.OpenApi;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDatabase(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddApiDocs();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

var app = builder.Build();

await app.Services.MigrateDatabaseAsync();

app.UseForwardedHeaders();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHealthChecks("/health");
app.MapApiDocs();
app.MapListProviders();
app.MapUpsertSourceItem();

await app.RunAsync();
