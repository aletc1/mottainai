namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>One movement of a change set with its classification before and after and what happened to it. <c>Description</c> and <c>CounterpartyName</c> are text written by third parties.</summary>
public sealed record ChangeSetItemDto(
    Guid TransactionId,
    DateOnly BookingDate,
    decimal Amount,
    string Currency,
    string? Description,
    string? CounterpartyName,
    Guid? BeforeCategoryId,
    string? BeforeCategory,
    Guid? AfterCategoryId,
    string? AfterCategory,
    string BeforeMovementType,
    string AfterMovementType,
    IReadOnlyList<Guid> TagsAdded,
    IReadOnlyList<Guid> TagsRemoved,
    string Outcome);
