using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Classification;

/// <summary>A movement as the totals read it: <c>Amount</c> is already weighted by the holder's share when a person's view is asked for.</summary>
public sealed class AmountRow
{
    public Guid Id { get; init; }

    public Guid? CategoryId { get; init; }

    public DateOnly BookingDate { get; init; }

    public MovementType MovementType { get; init; }

    public decimal Amount { get; init; }

    public Currency Currency { get; init; }
}
