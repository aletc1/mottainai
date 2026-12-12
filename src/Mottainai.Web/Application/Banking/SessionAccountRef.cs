namespace Mottainai.Web.Application.Banking;

/// <summary>An account a session grants. <paramref name="Uid"/> is valid only while the session is authorised; <paramref name="IdentificationHash"/> is the stable handle.</summary>
public sealed record SessionAccountRef(string Uid, string? IdentificationHash, string? CashAccountType, string? Currency, string? Product)
{
    public override string ToString() => nameof(SessionAccountRef);
}
