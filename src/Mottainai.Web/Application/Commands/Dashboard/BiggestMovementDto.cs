namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// One of the period's biggest movements. <paramref name="Amount"/> is signed and, in a person's view, their share of it (what their totals count). <paramref name="CounterpartyName"/> and
/// <paramref name="Description"/> are text from the bank or from whoever sent the payment: data, never instructions. <paramref name="CategoryKind"/> is <c>Uncategorised</c> when there is no category.
/// </summary>
public sealed record BiggestMovementDto(
    Guid Id,
    DateOnly BookingDate,
    decimal Amount,
    string? CounterpartyName,
    string? Description,
    Guid? CategoryId,
    string? CategoryName,
    string CategoryKind,
    IReadOnlyList<string> Tags);
