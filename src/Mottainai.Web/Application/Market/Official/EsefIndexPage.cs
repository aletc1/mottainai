namespace Mottainai.Web.Application.Market.Official;

/// <summary>A page of the index in the order the reports were added, oldest first, and how many reports match in all.</summary>
public sealed record EsefIndexPage(IReadOnlyList<EsefIndexEntry> Entries, int Total);
