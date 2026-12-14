namespace Mottainai.MarketTools.Fundamentals;

/// <summary>One report of filings.xbrl.org (an entry of its JSON:API <c>filings</c> list joined to its <c>entity</c>). Local only: it holds issuer names and identifiers.</summary>
internal sealed record EsefFiling(
    string Id,
    string Identifier,
    string EntityName,
    string Country,
    DateOnly PeriodEnd,
    DateTime? DateAdded,
    DateTime? Published,
    string? JsonUrl,
    string? PackageUrl,
    string? ReportUrl,
    string? FxoId)
{
    /// <summary>The entity identifier of a legal-entity-identifier filer is a 20-character LEI.</summary>
    public bool IsLei => Identifier.Length == 20 && Identifier.All(char.IsAsciiLetterOrDigit);
}
