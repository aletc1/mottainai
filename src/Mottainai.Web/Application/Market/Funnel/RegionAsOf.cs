namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>The oldest and the newest time of some stored data for a region.</summary>
public sealed record RegionAsOf(DateTimeOffset Oldest, DateTimeOffset Newest);
