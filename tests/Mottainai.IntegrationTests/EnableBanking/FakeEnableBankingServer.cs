using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Mottainai.IntegrationTests.EnableBanking;

/// <summary>
/// Enable Banking over WireMock: it checks every JWT the way the real API does (<c>kid</c> is the registered application, RS256 signature against its registered
/// public key, at most 24 h of life) and answers what the observed API answers when it does not (403 for an unknown application, <c>401 Wrong signature</c>), then
/// hands the request to <see cref="Route"/>. Everything it received is in <see cref="Requests"/>.
/// </summary>
internal sealed class FakeEnableBankingServer : IDisposable
{
    private readonly WireMockServer _server = WireMockServer.Start();
    private readonly ConcurrentDictionary<string, byte[]> _registered = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private readonly List<FakeRequest> _requests = [];

    public FakeEnableBankingServer(string registeredApplicationId, RSA registeredKey)
        : this() => _registered[registeredApplicationId] = registeredKey.ExportSubjectPublicKeyInfo();

    /// <summary>A server with no application registered: tests register the ones their connectors create (<see cref="Register"/>).</summary>
    public FakeEnableBankingServer()
    {
        _server.Given(Request.Create().WithPath("/*").UsingAnyMethod())
            .RespondWith(Response.Create().WithCallback(message =>
            {
                var request = new FakeRequest(
                    message.Method,
                    message.Path,
                    message.Query is { Count: > 0 } ? "?" + string.Join('&', message.Query.SelectMany(q => q.Value.Select(v => $"{q.Key}={Uri.EscapeDataString(v)}"))) : "",
                    (message.Headers ?? new Dictionary<string, WireMock.Types.WireMockList<string>>()).ToDictionary(h => h.Key.ToLowerInvariant(), h => string.Join(',', h.Value)),
                    message.Body ?? "");
                lock (_gate)
                {
                    _requests.Add(request);
                }

                var answer = Authenticate(request) ?? Route(request);
                var response = new WireMock.ResponseMessage
                {
                    StatusCode = answer.Status,
                    BodyData = new WireMock.Util.BodyData { DetectedBodyType = WireMock.Types.BodyType.String, BodyAsString = answer.Body },
                };
                response.AddHeader("Content-Type", "application/json");
                foreach (var header in answer.Headers ?? new Dictionary<string, string>())
                {
                    response.AddHeader(header.Key, header.Value);
                }

                return response;
            }));
    }

    public string Url => _server.Url!;

    /// <summary>What a person does in the Enable Banking Control Panel: upload the public certificate and get an application id.</summary>
    public void Register(string applicationId, string certificatePem)
    {
        using var certificate = X509Certificate2.CreateFromPem(certificatePem);
        using var rsa = certificate.GetRSAPublicKey()!;
        _registered[applicationId] = rsa.ExportSubjectPublicKeyInfo();
    }

    /// <summary>Decides the answer once the JWT has been accepted. By default everything is a 404.</summary>
    public Func<FakeRequest, FakeResponse> Route { get; set; } = _ => FakeResponse.Error(404, "NOT_FOUND");

    public IReadOnlyList<FakeRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    public void Dispose() => _server.Dispose();

    private FakeResponse? Authenticate(FakeRequest request)
    {
        var bearer = request.Header("authorization");
        var parts = bearer?.StartsWith("Bearer ", StringComparison.Ordinal) == true ? bearer["Bearer ".Length..].Split('.') : [];
        if (parts.Length != 3)
        {
            return new FakeResponse(401, """{"code":401,"message":"No token"}""");
        }

        using var header = JsonDocument.Parse(WebEncoders.Base64UrlDecode(parts[0]));
        using var claims = JsonDocument.Parse(WebEncoders.Base64UrlDecode(parts[1]));
        if (header.RootElement.GetProperty("kid").GetString() is not { } kid || !_registered.TryGetValue(kid, out var registeredPublicKey) || header.RootElement.GetProperty("alg").GetString() != "RS256")
        {
            return new FakeResponse(403, """{"code":403,"message":"Forbidden"}"""); // the spike: an unknown application id is a bare 403
        }

        using var rsa = RSA.Create();
        rsa.ImportSubjectPublicKeyInfo(registeredPublicKey, out _);
        var signed = Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}");
        if (!rsa.VerifyData(signed, WebEncoders.Base64UrlDecode(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
        {
            return new FakeResponse(401, """{"code":401,"message":"Wrong signature"}"""); // the spike: a wrong key is a bare 401
        }

        var lifetime = claims.RootElement.GetProperty("exp").GetInt64() - claims.RootElement.GetProperty("iat").GetInt64();
        if (claims.RootElement.GetProperty("iss").GetString() != "enablebanking.com" || claims.RootElement.GetProperty("aud").GetString() != "api.enablebanking.com"
            || lifetime is <= 0 or > 86400)
        {
            return new FakeResponse(401, """{"code":401,"message":"Invalid claims"}""");
        }

        return null;
    }
}
