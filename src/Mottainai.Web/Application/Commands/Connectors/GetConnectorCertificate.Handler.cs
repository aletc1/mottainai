using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed class GetConnectorCertificateHandler(IAppDbContext db, ICurrentUser current) : IRequestHandler<GetConnectorCertificate, ValueTask<Result<string>>>
{
    public async ValueTask<Result<string>> Handle(GetConnectorCertificate request, CancellationToken cancellationToken)
    {
        var connector = await db.EbApplications.SingleOrDefaultAsync(a => a.Id == request.ConnectorId && a.Status != EbApplicationStatus.Deleted, cancellationToken);
        if (connector is null)
        {
            return Result.Fail<string>(ErrorKind.NotFound, "connector-not-found");
        }

        if (!ConnectorRules.IsOperatedBy(connector, current.UserId))
        {
            return Result.Fail<string>(ErrorKind.Forbidden, "not-connector-owner");
        }

        return connector.PublicCertificatePem is { } pem ? Result.Ok(pem) : Result.Fail<string>(ErrorKind.NotFound, "no-certificate");
    }
}
