namespace Mottainai.IntegrationTests.EnableBanking;

internal sealed record FakeResponse(int Status, string Body = "{}", IReadOnlyDictionary<string, string>? Headers = null)
{
    public static FakeResponse Ok(string body) => new(200, body);

    public static FakeResponse Error(int status, string errorCode) => new(status, $$"""{"message":"text of the bank","code":{{status}},"error":"{{errorCode}}"}""");

    public static FakeResponse WithRetryAfter(int status, string errorCode, int seconds) =>
        new(status, $$"""{"message":"text of the bank","code":{{status}},"error":"{{errorCode}}"}""", new Dictionary<string, string> { ["Retry-After"] = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture) });
}
