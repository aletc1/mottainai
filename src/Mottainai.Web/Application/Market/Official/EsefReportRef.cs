namespace Mottainai.Web.Application.Market.Official;

/// <summary>What a report's facts are stamped with: the register's number for it (the "accession"), the day it became known and what that day is (<c>published</c> or the conservative <c>date-added</c>).</summary>
public sealed record EsefReportRef(string ReportId, DateOnly Filed, string DateBasis)
{
    /// <summary>The accession stored with the figures: short, and never confused with an SEC accession.</summary>
    public string Accession => $"esef:{ReportId}";
}
