namespace Mottainai.Web.Domain.Entities;

public sealed class ClassificationRule : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public int Priority { get; set; }

    public required string Conditions { get; set; }

    public required string Actions { get; set; }

    public bool IsSystem { get; set; }

    public bool IsActive { get; set; } = true;
}
