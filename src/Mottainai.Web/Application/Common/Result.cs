namespace Mottainai.Web.Application.Common;

/// <summary>The outcome of a use case that returns nothing. <see cref="Code"/> is a stable, technical kebab-case code the SPA can translate; never free text or data.</summary>
public record Result(ErrorKind Kind, string? Code)
{
    public bool IsSuccess => Kind == ErrorKind.None;

    public static Result Ok() => new(ErrorKind.None, null);

    public static Result Fail(ErrorKind kind, string code) => new(kind, code);

    public static Result<T> Ok<T>(T value) => new(value, ErrorKind.None, null);

    public static Result<T> Fail<T>(ErrorKind kind, string code) => new(default, kind, code);
}
