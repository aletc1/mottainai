namespace Mottainai.Web.Application.Common;

/// <summary>The outcome of a use case that returns a value on success. Created with <see cref="Result.Ok{T}"/> and <see cref="Result.Fail{T}"/>.</summary>
public sealed record Result<T>(T? Value, ErrorKind Kind, string? Code) : Result(Kind, Code);
