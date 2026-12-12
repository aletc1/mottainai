using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;

namespace Mottainai.Web.Infrastructure.EnableBanking.Keys;

/// <summary>
/// TEMPORARY (S5). Creates a throwaway connector key, signs a JWT with it through the real <see cref="IJwtSigner"/>, checks the signature against the public
/// certificate that came back (what Enable Banking will do) and deletes the key, whatever happened. The key is new each time and its name never reaches a bank.
/// </summary>
public sealed partial class ConnectorKeyDiagnostics(
    IConnectorKeyService keys, IJwtSigner signer, TimeProvider clock, ILogger<ConnectorKeyDiagnostics> logger) : IConnectorKeyDiagnostics
{
    // A key that was just created can take a few seconds to be usable for signing.
    private const int SignAttempts = 10;
    private static readonly TimeSpan SignRetryDelay = TimeSpan.FromSeconds(3);

    public async Task<ConnectorKeyDiagnosticResult> RunAsync(CancellationToken ct)
    {
        ConnectorKey? key = null;
        bool created = false, signed = false, verified = false, deleted = false;
        long createMs = 0, signMs = 0, deleteMs = 0;
        string? failure = null;
        try
        {
            var watch = Stopwatch.StartNew();
            key = await keys.CreateKeyAsync(Guid.CreateVersion7(), ct);
            created = true;
            createMs = watch.ElapsedMilliseconds;

            watch.Restart();
            var token = await SignAsync(key.KeyName, ct);
            signed = true;
            signMs = watch.ElapsedMilliseconds;

            verified = Verify(token, key.PublicCertificatePem);
            failure = verified ? null : "SIGNATURE_DOES_NOT_VERIFY";
        }
        catch (BankProviderException exception)
        {
            failure = exception.Reason ?? exception.GetType().Name;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            failure = exception.GetType().Name;
        }
        finally
        {
            if (key is not null)
            {
                var watch = Stopwatch.StartNew();
                try
                {
                    await keys.DeleteAsync(key.KeyName, CancellationToken.None);
                    deleted = true;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    failure ??= "DELETE_FAILED:" + (exception is BankProviderException provider ? provider.Reason ?? exception.GetType().Name : exception.GetType().Name);
                }

                deleteMs = watch.ElapsedMilliseconds;
            }
        }

        LogResult(logger, created, signed, verified, deleted, failure ?? "-");

        return new ConnectorKeyDiagnosticResult(created, signed, verified, deleted, createMs, signMs, deleteMs, failure);
    }

    private async Task<string> SignAsync(string keyName, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                // A fresh provider each time: nothing is cached from a previous run or key.
                return await new EnableBankingJwtProvider(signer, clock).GetTokenAsync(new BankConnector("diagnostic", keyName), ct).AsTask();
            }
            catch (ConnectorMisconfiguredException) when (attempt < SignAttempts)
            {
                await Task.Delay(SignRetryDelay, ct);
            }
        }
    }

    private static bool Verify(string token, string publicCertificatePem)
    {
        var parts = token.Split('.');
        using var certificate = X509Certificate2.CreateFromPem(publicCertificatePem);
        using var rsa = certificate.GetRSAPublicKey();

        return parts.Length == 3
            && rsa is not null
            && rsa.VerifyData(Rs256Jwt.SigningBytes($"{parts[0]}.{parts[1]}"), Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlDecode(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Connector key diagnostic. created={Created} signed={Signed} verified={Verified} deleted={Deleted} failure={Failure}")]
    private static partial void LogResult(ILogger logger, bool created, bool signed, bool verified, bool deleted, string failure);
}
