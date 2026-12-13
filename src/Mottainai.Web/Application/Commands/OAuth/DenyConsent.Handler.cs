using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.OAuth;

namespace Mottainai.Web.Application.Commands.OAuth;

public sealed class DenyConsentHandler(IMcpSettings settings, IMcpClientDirectory clients, ICurrentUser current, IAppDbContext db, TimeProvider clock)
    : IRequestHandler<DenyConsent, ValueTask<Result<DeniedConsent>>>
{
    public async ValueTask<Result<DeniedConsent>> Handle(DenyConsent request, CancellationToken cancellationToken)
    {
        if (!settings.Enabled)
        {
            return Result.Fail<DeniedConsent>(ErrorKind.NotFound, "mcp-disabled");
        }

        if (current.UserId is not { } userId || current.TenantId is null)
        {
            return Result.Fail<DeniedConsent>(ErrorKind.Forbidden, "no-family");
        }

        var resolved = await ConsentRequests.ResolveAsync(request.Request, clients, cancellationToken);
        if (resolved.Failure is { } failure)
        {
            return Result.Fail<DeniedConsent>(ErrorKind.Invalid, failure);
        }

        var (authorize, client) = (resolved.Request!, resolved.Client!);

        // Only to a redirect URI the directory matched against the client's registration, with the state it sent and the issuer (RFC 9207).
        var separator = authorize.RedirectUri.Contains('?', StringComparison.Ordinal) ? '&' : '?';
        var redirect = authorize.RedirectUri + separator + "error=access_denied&error_description=" + Uri.EscapeDataString("The person declined the connection.")
            + (authorize.State is { Length: > 0 } state ? "&state=" + Uri.EscapeDataString(state) : string.Empty)
            + "&iss=" + Uri.EscapeDataString(settings.Issuer);

        db.AuditLog.Add(AuditEntries.Create(userId, "mcp.consent.denied", clock.GetUtcNow(), "mcp_client", details: new { origin = "Mcp", client = client.IdentifiedBy ?? client.ClientId }));
        await db.SaveChangesAsync(cancellationToken);
        return Result.Ok(new DeniedConsent(redirect));
    }
}
