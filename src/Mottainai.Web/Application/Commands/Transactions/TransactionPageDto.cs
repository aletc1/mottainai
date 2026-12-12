namespace Mottainai.Web.Application.Commands.Transactions;

public sealed record TransactionPageDto(IReadOnlyList<TransactionDto> Items, int Total, int Page, int PageSize);
