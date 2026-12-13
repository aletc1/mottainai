using Mottainai.Web.Application.Commands.Classification;

namespace Mottainai.Web.Application.Commands.DashboardCards;

/// <summary>
/// A card with its rows and totals for the period. <paramref name="Totals"/> is the signed sum of the rows; when rows share movements, <paramref name="OverlapCount"/> is how many movements are counted more than
/// once in it, and the card says so instead of letting the reader add the rows up. The all-time pair is the same for the whole history (empty and zero when the card does not show that column).
/// </summary>
public sealed record DashboardCardDto(Guid Id, string Title, int Position, bool ShowAllTime, IReadOnlyList<CardRowDto> Rows, IReadOnlyList<AmountTotalDto> Totals, int OverlapCount, IReadOnlyList<AmountTotalDto> AllTimeTotals, int AllTimeOverlapCount);
