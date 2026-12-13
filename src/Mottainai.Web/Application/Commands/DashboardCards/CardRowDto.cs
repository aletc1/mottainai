using Mottainai.Web.Application.Commands.Classification;

namespace Mottainai.Web.Application.Commands.DashboardCards;

/// <summary>A row of a card with what it adds up to, one signed total per currency (never added across currencies). The node paths are the family's own names for them.</summary>
public sealed record CardRowDto(
    Guid Id,
    string Label,
    Guid? CategoryId,
    string? CategoryPath,
    Guid? TagId,
    string? TagPath,
    string Sign,
    IReadOnlyList<AmountTotalDto> Totals);
