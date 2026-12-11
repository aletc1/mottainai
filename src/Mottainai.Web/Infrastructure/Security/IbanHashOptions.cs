namespace Mottainai.Web.Infrastructure.Security;

public sealed class IbanHashOptions
{
    public const string SectionName = "Iban";

    /// <summary>Base64, at least 32 bytes. Locally a throwaway value from appsettings.Development.json; in Azure the Key Vault secret <c>Iban--HmacKey</c>.</summary>
    public string? HmacKey { get; set; }

    public const int MinimumKeyBytes = 32;
}
