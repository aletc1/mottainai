using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Connectors;

/// <summary>Stores the application id Enable Banking gave and checks it with <c>GET /application</c>, signed with the connector's own key.</summary>
public sealed record ValidateConnector(Guid ConnectorId, string ApplicationId) : IRequest<ValidateConnector, ValueTask<Result<ConnectorDto>>>;
