using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Connectors;

/// <summary>The public certificate (PEM) to upload to Enable Banking. It is not a secret, but only the connector's owner sets it up.</summary>
public sealed record GetConnectorCertificate(Guid ConnectorId) : IRequest<GetConnectorCertificate, ValueTask<Result<string>>>;
