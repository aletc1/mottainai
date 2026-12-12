using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Commands.Connectors;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Banking;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>
/// The part shared by connecting a bank and reconnecting one: check the bank and the type of customer, bind a single-use <c>state</c> to this person, tenant, connector and bank, and
/// ask Enable Banking for the address to send the person to. The state is saved <b>before</b> the person leaves, so the callback can always find it.
/// </summary>
public sealed class AuthorisationStarter(
    IAppDbContext db,
    ICurrentUser current,
    ICurrentPsu psu,
    IBankDataProvider provider,
    IBankingSettings settings,
    AspspCatalog catalog,
    TimeProvider clock)
{
    /// <summary>Long enough to log in at the bank (with a second factor), short enough that a lost redirect is useless soon.</summary>
    public static readonly TimeSpan StateLifetime = TimeSpan.FromMinutes(15);

    /// <summary>The consent is asked for slightly less than the bank's maximum: a request for exactly the limit is refused by some banks.</summary>
    public static readonly TimeSpan ConsentMargin = TimeSpan.FromHours(1);

    public static readonly TimeSpan DefaultConsent = TimeSpan.FromDays(90);

    public static readonly string[] PsuTypes = ["personal", "business"];

    public async Task<Result<StartedConnectionDto>> StartAsync(
        EbApplication connector, string aspspName, string country, string psuType, Guid? reconnectConnectionId, CancellationToken cancellationToken)
    {
        if (current.UserId is not { } userId)
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.Forbidden, "not-signed-in");
        }

        AspspInfo? bank;
        try
        {
            bank = (await catalog.ListAsync(connector, country, cancellationToken))
                .FirstOrDefault(b => string.Equals(b.Ref.Name, aspspName, StringComparison.Ordinal) && string.Equals(b.Ref.Country, country, StringComparison.OrdinalIgnoreCase));
        }
        catch (BankProviderException exception)
        {
            return ConnectorFailures.From<StartedConnectionDto>(exception);
        }

        if (bank is null || (bank.PsuTypes.Count > 0 && !bank.PsuTypes.Contains(psuType, StringComparer.OrdinalIgnoreCase)))
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.Invalid, "unknown-bank");
        }

        var now = clock.GetUtcNow();
        var validity = (bank.MaximumConsentValidity ?? DefaultConsent) - ConsentMargin;
        var (state, hash) = AuthorisationState.Generate();
        var authorisation = new BankAuthorisation
        {
            UserId = userId,
            EbApplicationId = connector.Id,
            BankConnectionId = reconnectConnectionId,
            AspspName = bank.Ref.Name,
            AspspCountry = bank.Ref.Country,
            PsuType = psuType,
            ValidUntil = now + validity,
            StateHash = hash,
            CreatedAt = now,
            ExpiresAt = now + StateLifetime,
        };
        db.BankAuthorisations.Add(authorisation);
        await db.SaveChangesAsync(cancellationToken);

        AuthorisationStarted started;
        try
        {
            var call = new BankCall(AspspCatalog.ToBankConnector(connector), bank.Ref, psu.Current);
            started = await provider.StartAuthorisationAsync(call, new AuthorisationRequest(bank.Ref, authorisation.ValidUntil, state, settings.CallbackUrl, psuType, "es"), cancellationToken);
        }
        catch (BankProviderException exception)
        {
            // The bank never saw this state: burn it so it cannot be used for anything.
            authorisation.ConsumedAt = now;
            authorisation.OutcomeCode = "start-failed";
            db.AuditLog.Add(AuditEntries.Create(userId, "bank.authorisation_failed", now, nameof(BankAuthorisation), authorisation.Id.ToString(), new { code = ConnectorFailures.CodeOf(exception) }));
            await db.SaveChangesAsync(cancellationToken);

            return ConnectorFailures.From<StartedConnectionDto>(exception);
        }

        db.AuditLog.Add(AuditEntries.Create(
            userId, "bank.authorisation_started", now, nameof(BankAuthorisation), authorisation.Id.ToString(), new { connectorId = connector.Id, reconnect = reconnectConnectionId is not null }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok(new StartedConnectionDto(started.Url));
    }
}
