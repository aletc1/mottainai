using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Connectors;

/// <summary>Generates the non-exportable key of a connector and keeps its public certificate for download.</summary>
public sealed record CreateConnectorKey(Guid ConnectorId) : IRequest<CreateConnectorKey, ValueTask<Result<ConnectorDto>>>;
