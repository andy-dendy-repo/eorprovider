using System.Text.Json;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// The admin API for one provider's core fields (needs <c>X-Import-Key</c>, <see cref="AdminApi"/>):
/// GET /api/admin/providers/{id} (everything, facts included), POST /api/admin/providers (create, visible; 201 + Location) and
/// PUT /api/admin/providers/{id} (replace core fields and services). Same validation and save as the edit page
/// (<see cref="SaveProviderHandler"/>); 400 validation problem on invalid input, 404 for an unknown id.
/// </summary>
public static class EditProviderEndpoint
{
    public static IEndpointRouteBuilder MapEditProvider(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminApi();
        group.MapGet("/providers/{id:int}", GetAsync).WithName("AdminGetProvider");
        group.MapPost("/providers", CreateAsync).WithName("AdminCreateProvider").WithJsonBody<SaveProviderRequest>();
        group.MapPut("/providers/{id:int}", UpdateAsync).WithName("AdminUpdateProvider").WithJsonBody<SaveProviderRequest>();
        return app;
    }

    private static async Task<Results<Ok<AdminProviderDetails>, NotFound>> GetAsync(
        int id, AppDbContext db, CancellationToken cancellationToken) =>
        await AdminProviderDetailsQuery.HandleAsync(db, id, cancellationToken) is { } details
            ? TypedResults.Ok(details)
            : TypedResults.NotFound();

    private static async Task<Results<Created<AdminProviderDetails>, ValidationProblem>> CreateAsync(
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (form, problem) = await ReadFormAsync(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var now = clock.GetUtcNow();
        if (await ValidateAsync(db, null, form!, now, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var provider = await SaveProviderHandler.SaveAsync(db, outputCache, null, form!, now, cancellationToken);
        var details = await AdminProviderDetailsQuery.HandleAsync(db, provider.Id, cancellationToken);
        return TypedResults.Created($"{AdminApi.Prefix}/providers/{provider.Id}", details);
    }

    private static async Task<Results<Ok<AdminProviderDetails>, NotFound, ValidationProblem>> UpdateAsync(
        int id,
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var provider = await SaveProviderHandler.LoadAsync(db, id, cancellationToken);
        if (provider is null)
        {
            return TypedResults.NotFound();
        }

        var (form, problem) = await ReadFormAsync(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var now = clock.GetUtcNow();
        if (await ValidateAsync(db, id, form!, now, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        await SaveProviderHandler.SaveAsync(db, outputCache, provider, form!, now, cancellationToken);
        return TypedResults.Ok((await AdminProviderDetailsQuery.HandleAsync(db, id, cancellationToken))!);
    }

    /// <summary>The body as a <see cref="ProviderForm"/>; an unknown entity model is a validation problem.</summary>
    private static async Task<(ProviderForm? Form, ValidationProblem? Problem)> ReadFormAsync(
        HttpRequest httpRequest, CancellationToken cancellationToken)
    {
        var (body, problem) = await AdminApi.ReadJsonAsync<SaveProviderRequest>(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return (null, problem);
        }

        var entityModel = EntityModel.Unknown;
        if (!string.IsNullOrWhiteSpace(body!.EntityModel) && !ApiEnums.TryParse(body.EntityModel, out entityModel))
        {
            return (null, AdminApi.Invalid(
                "entityModel", $"Use one of: {string.Join(", ", ApiEnums.Names<EntityModel>())}."));
        }

        return (new ProviderForm
        {
            Name = body.Name,
            Slug = body.Slug,
            Website = body.Website,
            BasePriceUsd = body.BasePriceUsd,
            CountriesCovered = body.CountriesCovered,
            FoundedYear = body.FoundedYear,
            HeadquartersCountry = body.HeadquartersCountry,
            EntityModel = entityModel,
            Services = body.Services?.ToList() ?? [],
            OwnedEntities = body.OwnedEntities,
        }, null);
    }

    /// <summary>Null when valid; else the errors with camelCase field names (the JSON names).</summary>
    private static async Task<ValidationProblem?> ValidateAsync(
        AppDbContext db, int? id, ProviderForm form, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var errors = await SaveProviderHandler.ValidateAsync(db, id, form, now, cancellationToken);
        return errors.Count == 0
            ? null
            : TypedResults.ValidationProblem(errors.ToDictionary(
                e => JsonNamingPolicy.CamelCase.ConvertName(e.Key), e => e.Value.ToArray(), StringComparer.Ordinal));
    }
}
