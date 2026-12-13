using Microsoft.AspNetCore.Mvc.ModelBinding;
using ModelContextProtocol;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>What an admin handler call ended with.</summary>
public enum AdminOutcome { Ok, NotFound, Invalid }

/// <summary>Factories of <see cref="AdminResult{T}"/>.</summary>
public static class AdminResult
{
    public static AdminResult<T> Ok<T>(T value) => new(AdminOutcome.Ok, value, AdminResult<T>.NoErrors);

    public static AdminResult<T> NotFound<T>() => new(AdminOutcome.NotFound, default, AdminResult<T>.NoErrors);

    public static AdminResult<T> Invalid<T>(IReadOnlyDictionary<string, string[]> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return new(AdminOutcome.Invalid, default, errors);
    }

    public static AdminResult<T> Invalid<T>(string field, string message) =>
        Invalid<T>(new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>
/// Result of an admin handler (shared by the admin API endpoints and the admin pages): <see cref="AdminOutcome.Ok"/> with a
/// value, <see cref="AdminOutcome.NotFound"/>, or <see cref="AdminOutcome.Invalid"/> with errors keyed by camelCase field name
/// (e.g. <c>name</c>, <c>sourceUrl</c>). Endpoints turn it into an HTTP result, pages copy the errors into <c>ModelState</c>,
/// admin MCP tools turn it into a tool error (<see cref="ToToolResult"/>).
/// </summary>
public sealed class AdminResult<T>
{
    internal static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    internal AdminResult(AdminOutcome outcome, T? value, IReadOnlyDictionary<string, string[]> errors)
    {
        Outcome = outcome;
        Value = value;
        Errors = errors;
    }

    public AdminOutcome Outcome { get; }

    /// <summary>Set when <see cref="Outcome"/> is <see cref="AdminOutcome.Ok"/>.</summary>
    public T? Value { get; }

    /// <summary>Field errors; empty unless <see cref="Outcome"/> is <see cref="AdminOutcome.Invalid"/>.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public bool IsOk => Outcome == AdminOutcome.Ok;

    /// <summary>The same not-found or invalid outcome for another value type (only valid when not <see cref="IsOk"/>).</summary>
    public AdminResult<TOther> Failed<TOther>() => Outcome switch
    {
        AdminOutcome.NotFound => AdminResult.NotFound<TOther>(),
        AdminOutcome.Invalid => AdminResult.Invalid<TOther>(Errors),
        _ => throw new InvalidOperationException("The result is OK."),
    };

    /// <summary>200 with the value, 404, or 400 ValidationProblem.</summary>
    public IResult ToOkResult() => ToResult(value => TypedResults.Ok(value));

    /// <summary>201 with the value and <c>Location</c>, 404, or 400 ValidationProblem.</summary>
    public IResult ToCreatedResult(Func<T, string> location)
    {
        ArgumentNullException.ThrowIfNull(location);
        return ToResult(value => TypedResults.Created(location(value), value));
    }

    /// <summary>204, 404, or 400 ValidationProblem.</summary>
    public IResult ToNoContentResult() => ToResult(_ => TypedResults.NoContent());

    /// <summary>
    /// For admin MCP tools: the value, or an <see cref="McpException"/> (a tool error the model sees) with
    /// <paramref name="notFoundMessage"/> or one <c>field: message</c> line per invalid field.
    /// </summary>
    public T ToToolResult(string notFoundMessage) => Outcome switch
    {
        AdminOutcome.Ok => Value!,
        AdminOutcome.NotFound => throw new McpException(notFoundMessage),
        _ => throw new McpException("Invalid input, nothing was saved:\n" + string.Join('\n', Errors.Select(error =>
            (error.Key.Length == 0 ? string.Empty : error.Key + ": ") + string.Join(' ', error.Value)))),
    };

    /// <summary>Adds the errors to <paramref name="modelState"/> under <c>{prefix}.{field}</c> (the page's bound input property).</summary>
    public void CopyErrorsTo(ModelStateDictionary modelState, string prefix = "Input")
    {
        ArgumentNullException.ThrowIfNull(modelState);
        foreach (var (field, messages) in Errors)
        {
            var key = field.Length == 0 ? string.Empty : string.IsNullOrEmpty(prefix) ? field : $"{prefix}.{field}";
            foreach (var message in messages)
            {
                modelState.AddModelError(key, message);
            }
        }
    }

    private IResult ToResult(Func<T, IResult> ok) => Outcome switch
    {
        AdminOutcome.Ok => ok(Value!),
        AdminOutcome.NotFound => TypedResults.NotFound(),
        _ => TypedResults.ValidationProblem(Errors.ToDictionary(e => e.Key, e => e.Value)),
    };
}
