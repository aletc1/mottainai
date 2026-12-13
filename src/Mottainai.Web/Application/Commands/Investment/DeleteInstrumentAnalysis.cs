using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Investment;

/// <summary>Removes one version from view (soft delete, audited). Any member of the family may do it from the app; no tool of the MCP server can.</summary>
public sealed record DeleteInstrumentAnalysis(string Key, int Version) : IRequest<DeleteInstrumentAnalysis, ValueTask<Result>>;
