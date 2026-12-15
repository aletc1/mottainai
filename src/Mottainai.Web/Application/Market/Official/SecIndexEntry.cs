namespace Mottainai.Web.Application.Market.Official;

/// <summary>One line of the EDGAR daily index: who filed which form on that day.</summary>
public sealed record SecIndexEntry(string Form, string Cik, DateOnly Filed);
