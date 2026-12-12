namespace Mottainai.Web.Domain.Enums;

/// <summary>
/// State of an Enable Banking connector. A connector is created <c>PendingKey</c>, gets its key (<c>PendingValidation</c>) and becomes <c>Active</c> once
/// <c>GET /application</c> accepts its application id. Values are stored as text, so new ones are appended.
/// </summary>
public enum EbApplicationStatus
{
    Active,
    Disabled,
    PendingKey,
    PendingValidation,
    Deleted,
}
