namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>What storing a company's accounts did, in counts: rows added, current rows replaced by a later version, current rows confirmed unchanged.</summary>
public sealed record OfficialStoreResult(int Added, int Superseded, int Confirmed);
