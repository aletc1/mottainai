namespace Mottainai.Web.Infrastructure.OAuth;

public sealed record RegistrationResult(string? ClientId, McpClientDocument? Document, DateTimeOffset IssuedAt, string? Error, string? Description, bool RateLimited)
{
    public static RegistrationResult Created(string clientId, McpClientDocument document, DateTimeOffset at) => new(clientId, document, at, null, null, false);

    public static RegistrationResult Invalid(string error, string description) => new(null, null, default, error, description, false);

    public static RegistrationResult TooMany() => new(null, null, default, "temporarily_unavailable", "too-many-registrations", true);
}
