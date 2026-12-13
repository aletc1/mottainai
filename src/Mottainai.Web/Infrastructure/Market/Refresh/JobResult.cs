namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>What a refresh run did, in counts only (never a symbol, a price or a name).</summary>
public sealed record JobResult(int Total, int Ok, int Failed, int Skipped);
