using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// One real account, whoever connected it. <c>EbIdentificationHash</c> is the stable key (unique per tenant); <c>EbAccountUid</c>
/// is valid only while the session is authorised and is rewritten on reconnect. Who holds the account is in <see cref="BankAccountHolder"/>.
/// </summary>
public sealed class BankAccount : ITenantScoped, ITimestamped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    /// <summary>Null for a card imported from files (docs/credit-cards.md), which no bank connection feeds.</summary>
    public Guid? BankConnectionId { get; set; }

    /// <summary>A card only: the account its bill is charged to. Null once that account is gone.</summary>
    public Guid? SettlementAccountId { get; set; }

    /// <summary>A card only: the text that tells its bill apart among the movements of the settlement account.</summary>
    public string? SettlementText { get; set; }

    /// <summary>A card only: bills charged on or after this date stop counting, because the card's purchases count instead.</summary>
    public DateOnly? ChargesIgnoredFrom { get; set; }

    /// <summary>A card only: purchases before this date are not imported, because the bill that paid them still counts.</summary>
    public DateOnly? PurchasesFrom { get; set; }

    public required string EbIdentificationHash { get; set; }

    public string? EbAccountUid { get; set; }

    /// <summary>Null for accounts without an IBAN (cards).</summary>
    public MaskedIban? IbanMasked { get; set; }

    public IbanHash? IbanHash { get; set; }

    public string? CashAccountType { get; set; }

    public Currency Currency { get; set; }

    public string? Name { get; set; }

    public string? Product { get; set; }

    public AccountKind Kind { get; set; }

    public string? DisplayName { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
