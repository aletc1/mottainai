using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>One tag on one transaction, with where it came from. A rule only removes the tags it put there itself.</summary>
public sealed class TransactionTag : ITenantScoped
{
    public Guid TenantId { get; set; }

    public Guid TransactionId { get; set; }

    public Guid TagId { get; set; }

    public TagSource Source { get; set; }

    /// <summary>The rule that added it, for a <see cref="TagSource.Rule"/> tag.</summary>
    public Guid? RuleId { get; set; }

    public Guid? ChangeSetId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
