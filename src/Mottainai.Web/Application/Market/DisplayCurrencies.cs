namespace Mottainai.Web.Application.Market;

/// <summary>The currencies the page can show an instrument in (the € / $ toggle). <c>null</c> keeps the instrument's own currency.</summary>
public static class DisplayCurrencies
{
    public static bool TryParse(string? value, out string? currency)
    {
        currency = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (string.Equals(value, "EUR", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "USD", StringComparison.OrdinalIgnoreCase))
        {
            currency = value.ToUpperInvariant();
            return true;
        }

        return false;
    }
}
