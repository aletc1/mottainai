using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed class ValidateConnectorHandler(IAppDbContext db, ICurrentUser current, IBankDataProvider provider, IBankingSettings settings, TimeProvider clock)
    : IRequestHandler<ValidateConnector, ValueTask<Result<ConnectorDto>>>
{
    public async ValueTask<Result<ConnectorDto>> Handle(ValidateConnector request, CancellationToken cancellationToken)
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

        if (connector.KeyVaultKeyName is null)
        {
            return Result.Fail<ConnectorDto>(ErrorKind.Conflict, "no-key");
        }

        var applicationId = request.ApplicationId?.Trim() ?? "";
        if (!ConnectorRules.IsPlausibleApplicationId(applicationId))
        {
            return Result.Fail<ConnectorDto>(ErrorKind.Invalid, "invalid-application-id");
        }

        // Only a connector still being set up takes an application id; an active one has live connections signed for its own, so a typo must not replace it.
        if (connector.Status != EbApplicationStatus.PendingValidation && !(connector.Status == EbApplicationStatus.Active && connector.EbAppId == applicationId))
        {
            return Result.Fail<ConnectorDto>(ErrorKind.Conflict, "connector-not-pending");
        }

        if (await db.EbApplications.AnyAsync(a => a.Id != connector.Id && a.EbAppId == applicationId && a.Status != EbApplicationStatus.Deleted, cancellationToken))
        {
            return Result.Fail<ConnectorDto>(ErrorKind.Conflict, "application-id-in-use");
        }

        var failure = await CheckAsync(applicationId, connector.KeyVaultKeyName, cancellationToken);
        var now = clock.GetUtcNow();
        if (failure is not null)
        {
            // The application id is stored even when it is refused (it is not a secret), so the person does not have to type it again after fixing the Control Panel.
            connector.EbAppId = applicationId;
            db.AuditLog.Add(AuditEntries.Create(current.UserId, "connector.validation_failed", now, nameof(EbApplication), connector.Id.ToString(), new { code = failure.Code }));
            await db.SaveChangesAsync(cancellationToken);

            return Result.Fail<ConnectorDto>(failure.Kind, failure.Code!);
        }

        connector.EbAppId = applicationId;
        connector.Status = EbApplicationStatus.Active;
        connector.ValidatedAt = now;
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "connector.validated", now, nameof(EbApplication), connector.Id.ToString()));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok(ConnectorMapping.ToDto(connector, current, 0, 0));
    }

    private async Task<Result?> CheckAsync(string applicationId, string keyName, CancellationToken cancellationToken)
    {
        ConnectorInfo info;
        try
        {
            info = await provider.ValidateConnectorAsync(new BankConnector(applicationId, keyName), cancellationToken);
        }
        catch (BankProviderException exception)
        {
            return ConnectorFailures.From(exception);
        }

        if (!info.Active)
        {
            return Result.Fail(ErrorKind.Invalid, "connector-not-active");
        }

        if (string.Equals(info.Environment, "SANDBOX", StringComparison.OrdinalIgnoreCase) && !settings.AllowSandboxConnectors)
        {
            return Result.Fail(ErrorKind.Invalid, "not-production");
        }

        // Enable Banking matches the redirect URL exactly: a different spelling would fail later, at the bank, with a worse message.
        if (!info.RedirectUrls.Contains(settings.CallbackUrl, StringComparer.Ordinal))
        {
            return Result.Fail(ErrorKind.Invalid, "redirect-url-not-registered");
        }

        return null;
    }
}
