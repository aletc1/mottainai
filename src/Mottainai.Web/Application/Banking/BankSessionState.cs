namespace Mottainai.Web.Application.Banking;

public enum BankSessionState
{
    Authorized,
    PendingAuthorization,
    Expired,
    Revoked,
    Closed,
    Cancelled,
    Invalid,
    Other,
}
