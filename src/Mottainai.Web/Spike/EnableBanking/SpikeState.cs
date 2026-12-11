namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>What the signed <c>state</c> carries through the bank redirect.</summary>
public sealed record SpikeState(string App, string Aspsp, string Country, string Nonce);
