namespace Mottainai.Web.Application.Banking;

/// <summary>
/// Proves in the running environment that the app can create a connector key, sign an Enable Banking JWT with it and verify the signature with the public
/// certificate, then removes the key. TEMPORARY: it exists to show S5 works in Azure and is removed once that is confirmed.
/// </summary>
public interface IConnectorKeyDiagnostics
{
    Task<ConnectorKeyDiagnosticResult> RunAsync(CancellationToken ct);
}
