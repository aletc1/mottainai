using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>"Refresh now". <paramref name="Scope"/> is a venue code for <c>EndOfDay</c> and is fixed for the other kinds. A conflict when the same run is already queued or running.</summary>
public sealed record QueueMarketRun(string Kind, string? Scope) : IRequest<QueueMarketRun, ValueTask<Result>>;
