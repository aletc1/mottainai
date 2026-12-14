using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The list of a scope in a run (the latest when none is given): global, region:Europe, sector:technology, industry:software, region:US,sector:health or index:ibex35.</summary>
public sealed record GetFocusList(string? Scope, Guid? Run) : IRequest<GetFocusList, ValueTask<Result<FocusListDto>>>;
