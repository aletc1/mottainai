namespace Mottainai.Web.Application.Common;

/// <summary>How a use case failed, so a controller can map it to a status code without knowing the use case.</summary>
public enum ErrorKind
{
    None,
    NotFound,
    Conflict,
    Invalid,
    Forbidden,

    /// <summary>A dependency (the bank provider, Key Vault) failed or is unreachable; the person can retry later.</summary>
    Unavailable,
}
