using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.OAuth;

namespace Mottainai.Web.Application.Commands.ConnectedApps;

/// <summary>The current person's MCP connections, newest first.</summary>
public sealed record ListConnectedApps : IRequest<ListConnectedApps, ValueTask<Result<IReadOnlyList<ConnectedApp>>>>;
