namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed record ChangeSetPageDto(IReadOnlyList<ChangeSetDto> Items, int Total, int Page, int PageSize);
