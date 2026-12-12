namespace Mottainai.Web.Domain.Enums;

/// <summary>State of a bank connection (an Enable Banking session).</summary>
public enum ConnectionStatus
{
    Active,
    Expiring,
    Expired,
    Revoked,
    Error,
}
