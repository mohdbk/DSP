using Dsp.Platform.Domain;
using Microsoft.AspNetCore.Http;

namespace Dsp.Platform.Web.Endpoints;

/// <summary>Translates application <see cref="Result"/>s to HTTP responses (RFC 7807 problem details on failure).</summary>
public static class ResultExtensions
{
    public static IResult ToHttp<T>(this Result<T> result, Func<T, IResult>? onSuccess = null) =>
        result.IsSuccess ? (onSuccess?.Invoke(result.Value) ?? TypedResults.Ok(result.Value)) : result.Error.ToProblem();

    public static IResult ToHttp(this Result result, Func<IResult>? onSuccess = null) =>
        result.IsSuccess ? (onSuccess?.Invoke() ?? TypedResults.NoContent()) : result.Error.ToProblem();

    /// <summary>The problem response; translatable messages (<see cref="Error.Text"/>, <see cref="Error.FieldMessages"/>) are written in the reader's language.</summary>
    public static IResult ToProblem(this Error error) =>
        error.Text is null && error.FieldMessages is null ? Render(error) : new LocalizedProblem(error);

    internal static IResult Render(Error error)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = error.Code };
        foreach (var (key, value) in error.Extensions ?? new Dictionary<string, object?>())
        {
            extensions.TryAdd(key, value);
        }

        if (error.Type == ErrorType.Validation)
        {
            return TypedResults.ValidationProblem(
                errors: error.Details ?? new Dictionary<string, string[]>(),
                detail: error.Description,
                title: "One or more validation errors occurred.",
                extensions: extensions);
        }

        var (status, title) = error.Type switch
        {
            ErrorType.NotFound => (StatusCodes.Status404NotFound, "Not found"),
            ErrorType.Conflict => (StatusCodes.Status409Conflict, "Conflict"),
            ErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden"),
            ErrorType.Unavailable => (StatusCodes.Status503ServiceUnavailable, "Service unavailable"),
            _ => (StatusCodes.Status400BadRequest, "Bad request"),
        };

        return TypedResults.Problem(detail: error.Description, statusCode: status, title: title, extensions: extensions);
    }
}
