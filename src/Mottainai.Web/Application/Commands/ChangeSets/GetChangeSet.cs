using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed record GetChangeSet(Guid Id) : IRequest<GetChangeSet, ValueTask<Result<ChangeSetDto>>>;
