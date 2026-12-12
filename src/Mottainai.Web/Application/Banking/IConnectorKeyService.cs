namespace Mottainai.Web.Application.Banking;

/// <summary>
/// Creates and removes the signing keys of connectors. A private key is non-exportable in Key Vault: it can sign but never leave. Only the public
/// certificate is returned.
/// </summary>
public interface IConnectorKeyService
{
    /// <summary>Creates a new non-exportable RSA key with a self-signed certificate and returns the public certificate (PEM) to upload to Enable Banking.</summary>
    Task<ConnectorKey> CreateKeyAsync(Guid connectorId, CancellationToken ct);

    /// <summary>
    /// Imports an existing private key (PEM, UTF-8 bytes) as a non-exportable key. The buffer is zeroed before the call returns, so pass a copy the caller
    /// does not need; keep the PEM out of <see cref="string"/>s, which cannot be wiped.
    /// </summary>
    Task<ConnectorKey> ImportPemAsync(Guid connectorId, byte[] pemUtf8, CancellationToken ct);

    /// <summary>Deletes the key. A key that does not exist counts as deleted.</summary>
    Task DeleteAsync(string keyName, CancellationToken ct);
}
