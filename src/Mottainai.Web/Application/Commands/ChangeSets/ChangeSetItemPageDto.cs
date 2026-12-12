namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed record ChangeSetItemPageDto(IReadOnlyList<ChangeSetItemDto> Items, int Total, int Page, int PageSize);
