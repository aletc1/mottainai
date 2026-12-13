using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.OAuth;

namespace Mottainai.Web.Application.Commands.OAuth;

public sealed class GetConsentContextHandler(IMcpSettings settings, IMcpClientDirectory clients, ICurrentUser current, IAppDbContext db)
    : IRequestHandler<GetConsentContext, ValueTask<Result<ConsentContextDto>>>
{
    public async ValueTask<Result<ConsentContextDto>> Handle(GetConsentContext request, CancellationToken cancellationToken)
    {
        if (!settings.Enabled)
        {
            return Result.Fail<ConsentContextDto>(ErrorKind.NotFound, "mcp-disabled");
        }

        if (current.UserId is null || current.TenantId is null)
        {
            return Result.Fail<ConsentContextDto>(ErrorKind.Forbidden, "no-family");
        }

        var resolved = await ConsentRequests.ResolveAsync(request.Request, clients, cancellationToken);
        if (resolved.Failure is { } failure)
        {
            return Result.Fail<ConsentContextDto>(ErrorKind.Invalid, failure);
        }

        var (authorize, client) = (resolved.Request!, resolved.Client!);
        var offered = ConsentRequests.OfferedScopes(authorize, client);
        if (!offered.Contains(ConsentRequests.Read))
        {
            return Result.Fail<ConsentContextDto>(ErrorKind.Invalid, "client-cannot-read");
        }

        var family = await db.Tenants.Select(t => t.Name).SingleAsync(cancellationToken);
        var scopes = new List<ConsentScopeDto> { new(ConsentRequests.Read, true) };
        if (offered.Contains(ConsentRequests.Write))
        {
            scopes.Add(new ConsentScopeDto(ConsentRequests.Write, false));
        }

        if (offered.Contains(ConsentRequests.MarketRead))
        {
            scopes.Add(new ConsentScopeDto(ConsentRequests.MarketRead, false));
            if (offered.Contains(ConsentRequests.InvestmentWrite))
            {
                scopes.Add(new ConsentScopeDto(ConsentRequests.InvestmentWrite, false));
            }
        }

        return Result.Ok(new ConsentContextDto(
            new ConsentClientDto(client.Name, client.Source, client.IdentifiedBy, new Uri(authorize.RedirectUri).Host),
            new ConsentFamilyDto(family),
            scopes,
            offered.Contains(ConsentRequests.OfflineAccess),
            Unverified: true));
    }
}
