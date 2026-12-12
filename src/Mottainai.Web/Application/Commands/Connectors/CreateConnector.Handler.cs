using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed class CreateConnectorHandler(IAppDbContext db, ICurrentUser current, IBankingSettings settings, TimeProvider clock)
    : IRequestHandler<CreateConnector, ValueTask<Result<ConnectorDto>>>
{
    public async ValueTask<Result<ConnectorDto>> Handle(CreateConnector request, CancellationToken cancellationToken)
    {
        var name = request.Name?.Trim() ?? "";
        var capacity = request.Capacity ?? settings.DefaultConnectorCapacity;
        if (name.Length is 0 or > ConnectorRules.MaxNameLength || !ConnectorRules.IsValidCapacity(capacity) || current.UserId is not { } userId)
        {
            return Result.Fail<ConnectorDto>(ErrorKind.Invalid, "invalid-connector");
        }

        var now = clock.GetUtcNow();
        var connector = new EbApplication
        {
            OwnerUserId = userId,
            DisplayName = name,
            AccountCapacity = capacity,
            Status = EbApplicationStatus.PendingKey,
            CreatedAt = now,
        };

        db.EbApplications.Add(connector);
        db.AuditLog.Add(AuditEntries.Create(userId, "connector.created", now, nameof(EbApplication), connector.Id.ToString(), new { capacity }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok(ConnectorMapping.ToDto(connector, current, accountsUsed: 0, connectionCount: 0));
    }
}
