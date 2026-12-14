namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// A card the family put on its home page to follow a concept of its own (a house, its loans…): a title and a few rows, each a saved movement filter (<see cref="DashboardCardRow"/>). Shared by the whole family;
/// configuration, not data, so it can be deleted (the movements it adds up are never touched).
/// </summary>
public sealed class DashboardCard : ITenantScoped, ITimestamped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public required string Title { get; set; }

    /// <summary>Where the card sits among the family's cards, lowest first.</summary>
    public int Position { get; set; }

    /// <summary>Whether the card also shows, beside the period's figure, what each row adds up to over the whole history. On by default; a card that does not want the extra column turns it off.</summary>
    public bool ShowAllTime { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
