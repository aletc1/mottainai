using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.OAuth;

namespace Mottainai.Web.Application.Commands.OAuth;

public sealed class ApproveConsentHandler(IMcpSettings settings, IMcpClientDirectory clients, IConsentTickets tickets, ICurrentUser current)
    : IRequestHandler<ApproveConsent, ValueTask<Result<ApprovedConsent>>>
{
    public async ValueTask<Result<ApprovedConsent>> Handle(ApproveConsent request, CancellationToken cancellationToken)
    {
        if (!settings.Enabled)
        {
            return Result.Fail<ApprovedConsent>(ErrorKind.NotFound, "mcp-disabled");
        }

        // The tenant is the one of the person's session, fixed here for the life of the connection: nothing in the request can name another (ADR 0015).
        if (current.UserId is not { } userId || current.TenantId is not { } tenantId)
        {
            return Result.Fail<ApprovedConsent>(ErrorKind.Forbidden, "no-family");
        }

        var resolved = await ConsentRequests.ResolveAsync(request.Request, clients, cancellationToken);
        if (resolved.Failure is { } failure)
        {
            return Result.Fail<ApprovedConsent>(ErrorKind.Invalid, failure);
        }

        var (authorize, client) = (resolved.Request!, resolved.Client!);
        var offered = ConsentRequests.OfferedScopes(authorize, client);
        if (!offered.Contains(ConsentRequests.Read))
        {
            return Result.Fail<ApprovedConsent>(ErrorKind.Invalid, "client-cannot-read");
        }

        // What was ticked, never more than what was offered. Read is not optional and "staying connected" is not a choice on the screen.
        var granted = new List<string> { ConsentRequests.Read };
        if (offered.Contains(ConsentRequests.Write) && request.Scopes.Contains(ConsentRequests.Write))
        {
            granted.Add(ConsentRequests.Write);
        }

        // Market access is optional; saving an analysis is meaningless without reading the market, so it is only granted together with it.
        if (offered.Contains(ConsentRequests.MarketRead) && request.Scopes.Contains(ConsentRequests.MarketRead))
        {
            granted.Add(ConsentRequests.MarketRead);
            if (offered.Contains(ConsentRequests.InvestmentWrite) && request.Scopes.Contains(ConsentRequests.InvestmentWrite))
            {
                granted.Add(ConsentRequests.InvestmentWrite);
            }
        }

        if (offered.Contains(ConsentRequests.OfflineAccess))
        {
            granted.Add(ConsentRequests.OfflineAccess);
        }

        var ticket = await tickets.CreateAsync(new ConsentGrant(userId, tenantId, authorize.ClientId, authorize.RedirectUri, authorize.CodeChallenge, granted), cancellationToken);
        return Result.Ok(new ApprovedConsent(ticket, authorize.LocalUrl));
    }
}
