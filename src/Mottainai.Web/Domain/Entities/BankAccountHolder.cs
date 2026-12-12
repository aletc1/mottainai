namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// A family member who holds an account, with the share of it that is theirs. The shares of an account sum to 1, so the per-person
/// totals add up to the family total: a joint account's expense is split, never counted for each holder.
/// </summary>
public sealed class BankAccountHolder : ITenantScoped
{
    public Guid TenantId { get; set; }

    public Guid BankAccountId { get; init; }

    public Guid UserId { get; init; }

    public decimal Share { get; set; }
}
