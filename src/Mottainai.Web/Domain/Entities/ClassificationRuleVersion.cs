namespace Mottainai.Web.Domain.Entities;

/// <summary>One saved version of a rule. It holds the conditions, which can name a counterparty, so it lives in a tenant table and never in the audit log.</summary>
public sealed class ClassificationRuleVersion : ITenantScoped
{
    public Guid TenantId { get; set; }

    public Guid RuleId { get; set; }

    public int Version { get; set; }

    public required string Name { get; set; }

    public int Priority { get; set; }

    public bool IsActive { get; set; }

    public required string Conditions { get; set; }

    public required string Actions { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
