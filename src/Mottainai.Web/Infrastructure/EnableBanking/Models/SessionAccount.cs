namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>An account granted by the session. <c>Uid</c> is valid only while the session is authorised.</summary>
public sealed record SessionAccount(string Uid, string? CashAccountType, string? Currency, string? Product, string? IdentificationHash);
