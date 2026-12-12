using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>The family's change sets, newest first.</summary>
public sealed record ListChangeSets(int Page, int PageSize) : IRequest<ListChangeSets, ValueTask<Result<ChangeSetPageDto>>>;
