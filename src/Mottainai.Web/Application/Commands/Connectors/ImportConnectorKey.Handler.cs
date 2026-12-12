using System.Security.Cryptography;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed class ImportConnectorKeyHandler(IAppDbContext db, ICurrentUser current, IConnectorKeyService keys, TimeProvider clock, ILogger<ImportConnectorKeyHandler> logger)
    : IRequestHandler<ImportConnectorKey, ValueTask<Result<ConnectorDto>>>
{
    public async ValueTask<Result<ConnectorDto>> Handle(ImportConnectorKey request, CancellationToken cancellationToken)
    {
        var handedOver = false;
        try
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
                handedOver = true;
                key = await keys.ImportPemAsync(connector.Id, request.PemUtf8, cancellationToken);
            }
            catch (ArgumentException)
            {
                // Not an RSA private key, or too short. The reason is ours; nothing from the file is echoed.
                return Result.Fail<ConnectorDto>(ErrorKind.Invalid, "invalid-key");
            }
            catch (CryptographicException)
            {
                return Result.Fail<ConnectorDto>(ErrorKind.Invalid, "invalid-key");
            }
            catch (BankProviderException exception)
            {
                ConnectorFailureLog.KeyFailed(logger, exception);
                return ConnectorFailures.From<ConnectorDto>(exception);
            }

            connector.KeyVaultKeyName = key.KeyName;
            connector.PublicCertificatePem = key.PublicCertificatePem;
            connector.Status = EbApplicationStatus.PendingValidation;
            db.AuditLog.Add(AuditEntries.Create(current.UserId, "connector.key_imported", clock.GetUtcNow(), nameof(EbApplication), connector.Id.ToString()));

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                await TryDeleteAsync(key.KeyName);
                throw;
            }

            return Result.Ok(ConnectorMapping.ToDto(connector, current, 0, 0));
        }
        finally
        {
            if (!handedOver)
            {
                CryptographicOperations.ZeroMemory(request.PemUtf8);
            }
        }
    }

    private async Task TryDeleteAsync(string keyName)
    {
        try
        {
            await keys.DeleteAsync(keyName, CancellationToken.None);
        }
        catch (BankProviderException)
        {
            // The original failure is the one that matters.
        }
    }
}
