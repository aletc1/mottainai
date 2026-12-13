using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.ConnectedApps;

/// <summary>Ends one of the current person's MCP connections: the next call and the next refresh of that client are refused.</summary>
public sealed record RevokeConnectedApp(string Id) : IRequest<RevokeConnectedApp, ValueTask<Result>>;
