namespace Mottainai.Web.Application.Market.Official;

/// <summary>A rough token count, characters over four (English), enough to budget an answer; no model is called.</summary>
public static class TokenEstimate
{
    public static int Of(string text) => (text.Length + 3) / 4;
}
