namespace Mottainai.Web.Application.Market.Official;

/// <summary>One tagged note of a report as the report wrote it (HTML, third-party text), under the application's key for it: converted to plain text before it is stored, never rendered.</summary>
public sealed record EsefTextBlock(string Key, string Html, DateOnly PeriodEnd);
