using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The movements of a scope in a run against the one before: stored for the global list and each region, computed from the two runs for the others.</summary>
public sealed record GetFocusChanges(string? Scope, Guid? Run) : IRequest<GetFocusChanges, ValueTask<Result<FocusChangesDto>>>;
