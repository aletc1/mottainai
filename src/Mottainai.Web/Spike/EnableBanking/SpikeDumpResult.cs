namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>Aggregate outcome of a dump: counts and error codes only.</summary>
public sealed record SpikeDumpResult(string Directory, IReadOnlyList<SpikeAccountDump> Accounts, IReadOnlyDictionary<string, int> Errors);
