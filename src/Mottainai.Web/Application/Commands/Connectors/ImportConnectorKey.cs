using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Connectors;

/// <summary>
/// Fallback to <see cref="CreateConnectorKey"/>: imports a private key the person already registered in Enable Banking. The PEM travels as bytes and is wiped by the key
/// service (and by the handler when it never gets that far): a <see cref="string"/> cannot be wiped.
/// </summary>
public sealed record ImportConnectorKey(Guid ConnectorId, byte[] PemUtf8) : IRequest<ImportConnectorKey, ValueTask<Result<ConnectorDto>>>
{
    public override string ToString() => nameof(ImportConnectorKey);
}
