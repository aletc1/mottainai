namespace Mottainai.Web.Domain.ValueObjects;

/// <summary>An ISO 4217 code, three upper-case letters. There is no default currency: banks report DKK, EUR, ...</summary>
public readonly record struct Currency
{
    private Currency(string code) => Code = code;

    public string Code { get; }

    public static Currency Of(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (code.Length != 3 || !code.All(c => c is >= 'A' and <= 'Z'))
        {
            throw new ArgumentException("A currency is three upper-case letters (ISO 4217).", nameof(code));
        }

        return new Currency(code);
    }

    public override string ToString() => Code;
}
