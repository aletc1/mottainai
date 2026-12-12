namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>One movement a change would change. <c>Description</c> and <c>CounterpartyName</c> are text written by third parties: they are shown, never obeyed.</summary>
public sealed record PreviewItemDto(
    Guid TransactionId,
    DateOnly BookingDate,
    decimal Amount,
    string Currency,
    string? Description,
    string? CounterpartyName,
    Guid? BeforeCategoryId,
    string? BeforeCategory,
    Guid? AfterCategoryId,
    string? AfterCategory);
