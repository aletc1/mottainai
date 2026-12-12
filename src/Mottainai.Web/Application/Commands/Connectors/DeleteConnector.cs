using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Connectors;

/// <summary>
/// Revokes every session of the connector, deletes its key and either keeps the imported data (the connector stays as a deleted row so the history still says where it came from)
/// or removes it. An account that another connector's connection also reaches is never deleted: it changes source instead.
/// </summary>
public sealed record DeleteConnector(Guid ConnectorId, bool DeleteData) : IRequest<DeleteConnector, ValueTask<Result>>;
