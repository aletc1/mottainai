using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Abstractions;

/// <summary>Keyed hash of an IBAN. The key comes from configuration (Key Vault in Azure) and is never stored in the database.</summary>
public interface IIbanHasher
{
    IbanHash Hash(string iban);
}
