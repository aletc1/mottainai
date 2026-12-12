using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>One transaction of a change set, with its classification before and after (JSON: category, movement type, source, rule, lock and tags).</summary>
public sealed class ChangeSetItem : ITenantScoped
{
    public Guid TenantId { get; set; }

    public Guid ChangeSetId { get; set; }

    public Guid TransactionId { get; set; }

    public required string Before { get; set; }

    public required string After { get; set; }

    public ItemOutcome Outcome { get; set; }
}
