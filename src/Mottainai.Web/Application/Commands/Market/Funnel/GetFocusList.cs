using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The list of a scope in a run (the latest when none is given): global, region:Europe, sector:technology, industry:software, region:US,sector:health or index:ibex35. <c>NoAlerts</c> and <c>NoDebtAlerts</c> hide the companies whose stored warning checks have an alert (any, or in the debt question): ranks stay as they are and the count of the hidden is given. <c>WithAnalysisMarks</c> adds the family's own "analysed on" mark to each row: only the app's page asks (MCP's investment tools never read a family table).</summary>
public sealed record GetFocusList(string? Scope, Guid? Run, bool NoAlerts = false, bool NoDebtAlerts = false, bool WithAnalysisMarks = false) : IRequest<GetFocusList, ValueTask<Result<FocusListDto>>>;
