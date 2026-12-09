using Microsoft.AspNetCore.Http.HttpResults;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>Outcome of an admin write (shared by an admin page and its API endpoint).</summary>
public enum WriteStatus { Saved, Created, NotFound, Invalid, Conflict }

/// <summary>
/// An admin write's outcome: the saved row, or why nothing was saved. <see cref="Errors"/> are keyed by JSON field name.
/// Build with <see cref="WriteResult"/>; turn into HTTP with <see cref="WriteResult.ToHttp{T}"/>.
/// </summary>
public sealed record WriteResult<T>(WriteStatus Status, T? Value, IReadOnlyDictionary<string, string[]> Errors)
    where T : class
{
    public bool Succeeded => Status is WriteStatus.Saved or WriteStatus.Created;
}

/// <summary>Factories for <see cref="WriteResult{T}"/> and its HTTP mapping.</summary>
public static class WriteResult
{
    private static readonly Dictionary<string, string[]> NoErrors = [];

    public static WriteResult<T> Saved<T>(T value, bool created = false)
        where T : class =>
        new(created ? WriteStatus.Created : WriteStatus.Saved, value, NoErrors);

    public static WriteResult<T> NotFound<T>()
        where T : class =>
        new(WriteStatus.NotFound, null, NoErrors);

    public static WriteResult<T> Invalid<T>(FieldErrors errors)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(errors);
        return new(WriteStatus.Invalid, null, errors.ToDictionary());
    }

    public static WriteResult<T> Conflict<T>(string field, string message)
        where T : class =>
        new(WriteStatus.Conflict, null, new Dictionary<string, string[]> { [field] = [message] });

    /// <summary>
    /// 200 with the row, 201 with the row and <c>Location: {location}</c>, 404, or 400 validation problem. A conflict is mapped
    /// to 400 here; endpoints that can conflict answer 409 themselves first.
    /// </summary>
    public static Results<Ok<T>, Created<T>, NotFound, ValidationProblem> ToHttp<T>(WriteResult<T> result, Func<T, string> location)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(location);
        return result.Status switch
        {
            WriteStatus.Saved => TypedResults.Ok(result.Value!),
            WriteStatus.Created => TypedResults.Created(location(result.Value!), result.Value!),
            WriteStatus.NotFound => TypedResults.NotFound(),
            _ => TypedResults.ValidationProblem(result.Errors.ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal)),
        };
    }
}
