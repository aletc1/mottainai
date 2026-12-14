namespace Mottainai.Web.Application.Market.Official;

/// <summary>A filing named in a company's record: the accession, the form, the day it was filed, the period it covers and the main document.</summary>
public sealed record SecFilingRef(string Accession, string Form, DateOnly FiledOn, DateOnly? ReportDate, string? PrimaryDocument);
