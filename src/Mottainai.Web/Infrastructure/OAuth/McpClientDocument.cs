namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>What a client says about itself, in a Client ID Metadata Document or a dynamic registration request, after validation.</summary>
public sealed record McpClientDocument(string? ClientId, string Name, IReadOnlyList<Uri> RedirectUris, bool RefreshToken, IReadOnlyList<string> Scopes);
