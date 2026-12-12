using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Domain.Entities;

public sealed class Balance : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid BankAccountId { get; set; }

    /// <summary>The bank's own code (ITBD, ITAV, OTHR, ...): free text, not an enum.</summary>
    public required string BalanceType { get; set; }

    public Money Amount { get; set; }

    public DateOnly? ReferenceDate { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}
