namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>Money as the API sends it: a decimal string and a currency. Parsed to <see cref="decimal"/>, never to a float.</summary>
public sealed record TransactionAmount(string Currency, decimal Amount);
