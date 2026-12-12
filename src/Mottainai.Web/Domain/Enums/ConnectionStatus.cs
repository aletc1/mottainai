namespace Mottainai.Web.Domain.Enums;

/// <summary>State of a bank connection (an Enable Banking session). Only Active, Expired, Revoked and Error are stored; the others are computed (<c>BankConnection.StatusAt</c>). Appended, never reordered.</summary>
public enum ConnectionStatus
{
    Active,
    Expiring,
    Expired,
    Revoked,
    Error,

    /// <summary>The consent ends within <see cref="Entities.BankConnection.ExpiringSoonDays"/> days. Computed, never stored.</summary>
    ExpiringSoon,

    /// <summary>The bank refused or was unavailable and the next attempt waits for its backoff. Computed, never stored.</summary>
    RateLimited,
}
