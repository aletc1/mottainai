namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>Creditor or debtor of a transaction. Only the name is modelled; the raw JSON keeps the rest.</summary>
public sealed record Party(string? Name);
