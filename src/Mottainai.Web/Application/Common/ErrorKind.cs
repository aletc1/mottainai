namespace Mottainai.Web.Application.Common;

/// <summary>How a use case failed, so a controller can map it to a status code without knowing the use case.</summary>
public enum ErrorKind
{
    None,
    NotFound,
    Conflict,
    Invalid,
    Forbidden,
}
