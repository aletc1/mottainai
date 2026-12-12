namespace Mottainai.Web.Application.Banking;

/// <summary>
/// What a connector-key diagnostic found, step by step. Only booleans, timings and a technical code: nothing of the key or the token. <paramref name="Failure"/>
/// says why the first failing step failed (a reason or exception type name), never a message.
/// </summary>
public sealed record ConnectorKeyDiagnosticResult(bool Created, bool JwtSigned, bool Verified, bool Deleted, long CreateMs, long SignMs, long DeleteMs, string? Failure);
