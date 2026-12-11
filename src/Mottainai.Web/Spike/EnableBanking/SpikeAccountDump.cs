namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>Counts for one account of a dump (the label is <c>acc01</c>, <c>acc02</c>... never the account id).</summary>
public sealed record SpikeAccountDump(string Label, int TransactionPages, int Transactions, bool UsedFallback);
