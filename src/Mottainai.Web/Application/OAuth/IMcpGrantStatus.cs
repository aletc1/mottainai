namespace Mottainai.Web.Application.OAuth;

/// <summary>Is an MCP connection (one OpenIddict authorisation) still usable? Never cached: revoking must be felt on the next call, on every replica.</summary>
public interface IMcpGrantStatus
{
    Task<bool> IsActiveAsync(string authorizationId, CancellationToken cancellationToken);
}
