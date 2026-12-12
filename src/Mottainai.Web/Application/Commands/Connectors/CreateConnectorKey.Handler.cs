using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed class CreateConnectorKeyHandler(IAppDbContext db, ICurrentUser current, IConnectorKeyService keys, TimeProvider clock, ILogger<CreateConnectorKeyHandler> logger)
    : IRequestHandler<CreateConnectorKey, ValueTask<Result<ConnectorDto>>>
{
    public async ValueTask<Result<ConnectorDto>> Handle(CreateConnectorKey request, CancellationToken cancellationToken)
    {
        var connector = await db.EbApplications.SingleOrDefaultAsync(a => a.Id == request.ConnectorId && a.Status != EbApplicationStatus.Deleted, cancellationToken);
        if (connector is null)
        {
            return Result.Fail<ConnectorDto>(ErrorKind.NotFound, "connector-not-found");
        }

        if (!ConnectorRules.IsOperatedBy(connector, current.UserId))
        {
            return Result.Fail<ConnectorDto>(ErrorKind.Forbidden, "not-connector-owner");
        }

        if (connector.KeyVaultKeyName is not null || connector.Status != EbApplicationStatus.PendingKey)
        {
            return Result.Fail<ConnectorDto>(ErrorKind.Conflict, "key-exists");
        }

        ConnectorKey key;
        try
        {
            key = await keys.CreateKeyAsync(connector.Id, cancellationToken);
        }
        catch (BankProviderException exception)
        {
            ConnectorFailureLog.KeyFailed(logger, exception);
            return ConnectorFailures.From<ConnectorDto>(exception);
        }

        connector.KeyVaultKeyName = key.KeyName;
        connector.PublicCertificatePem = key.PublicCertificatePem;
        connector.Status = EbApplicationStatus.PendingValidation;
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "connector.key_created", clock.GetUtcNow(), nameof(EbApplication), connector.Id.ToString()));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // The key exists but nothing points at it: remove it, or it would sit in the vault (and its name be blocked for 90 days) with nobody knowing.
            await TryDeleteAsync(key.KeyName);
            throw;
        }

        return Result.Ok(ConnectorMapping.ToDto(connector, current, 0, 0));
    }

    private async Task TryDeleteAsync(string keyName)
    {
        try
        {
            await keys.DeleteAsync(keyName, CancellationToken.None);
        }
        catch (BankProviderException)
        {
            // Nothing more can be done here; the original failure is the one that matters.
        }
    }
}
