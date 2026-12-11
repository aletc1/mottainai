namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>A saved session on disk. <c>Directory</c> holds <c>session.json</c> and the dumps.</summary>
public sealed record SpikeSessionEntry(string App, string Aspsp, string SessionId, string Directory, IReadOnlyList<string> AccountUids);
