using Microsoft.Extensions.Options;
using OpenIddict.Server;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// Resolves the OpenIddict server options when the host starts, so a deployment without signing and encryption keys stops there with OpenIddict's own message
/// instead of failing the first request, which could be anyone's sign-in. Development certificates are never created for a deployed instance.
/// </summary>
public sealed class OAuthKeysValidator(IOptionsMonitor<OpenIddictServerOptions> options) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = options.CurrentValue;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
