using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// One line of a card: the booked movements that are in a category (with its subtree) and/or carry a tag (with its subtree), optionally only money out or only money in. At least one of the two nodes is set;
/// with both, a movement must match both. The total is always computed from the movements, never stored.
/// </summary>
public sealed class DashboardCardRow : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid CardId { get; set; }

    public int Position { get; set; }

    public required string Label { get; set; }

    public Guid? CategoryId { get; set; }

    public Guid? TagId { get; set; }

    public CardRowSign Sign { get; set; }
}
