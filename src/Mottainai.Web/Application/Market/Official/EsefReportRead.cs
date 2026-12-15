namespace Mottainai.Web.Application.Market.Official;

/// <summary>What was kept of a report: the facts of the mapped concepts (as if they were facts of a filing), the notes the application stores, the language the notes are written in and how many facts the report holds.</summary>
public sealed record EsefReportRead(CompanyFacts Facts, IReadOnlyList<EsefTextBlock> Notes, string? Language, int FactCount);
