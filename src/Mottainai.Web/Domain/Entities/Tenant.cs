namespace Mottainai.Web.Domain.Entities;

/// <summary>One family. It is the tenant itself, so it has no tenant_id: the query filter uses its own id.</summary>
public sealed class Tenant
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required string Name { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The IANA zone of the family's calendar: it decides what "today" and "this month" are. Madrid until a family says otherwise.</summary>
    public string TimeZone { get; set; } = DefaultTimeZone;

    public const string DefaultTimeZone = "Europe/Madrid";
}
