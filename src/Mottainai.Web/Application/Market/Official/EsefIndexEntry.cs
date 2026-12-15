namespace Mottainai.Web.Application.Market.Official;

/// <summary>One report as the register's index lists it: who filed it (the LEI and the name the register holds), for which period, when it was added and published, and where its xBRL-JSON is.</summary>
public sealed record EsefIndexEntry(string ReportId, string Lei, string Name, string? Country, DateOnly PeriodEnd, DateTimeOffset AddedAt, DateTimeOffset? PublishedAt, string? JsonUrl, string? ReportUrl);
