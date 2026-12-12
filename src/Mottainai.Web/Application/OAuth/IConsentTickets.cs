namespace Mottainai.Web.Application.OAuth;

/// <summary>Single-use consent tickets. The consent API creates one and the authorisation endpoint spends it.</summary>
public interface IConsentTickets
{
    /// <summary>Stores the grant and returns the opaque value for the ticket cookie. Only its hash is stored.</summary>
    Task<string> CreateAsync(ConsentGrant grant, CancellationToken cancellationToken);

    /// <summary>Returns the grant and deletes it, or null if the value is unknown, expired or already spent. Two concurrent calls: exactly one wins.</summary>
    Task<ConsentGrant?> ConsumeAsync(string ticket, CancellationToken cancellationToken);
}
