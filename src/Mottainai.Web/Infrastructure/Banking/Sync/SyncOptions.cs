namespace Mottainai.Web.Infrastructure.Banking.Sync;

/// <summary>Configuration section <c>Sync</c>: the unattended schedule, the bank budget and the reconciliation windows (docs/sync.md).</summary>
public sealed class SyncOptions
{
    public const string SectionName = "Sync";

    /// <summary>Turns the scheduler off (tests that plan a window by hand, local work). The import worker is unaffected.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>The zone the windows are expressed in. Daylight-saving changes are followed, so 06:30 stays 06:30 on the wall clock.</summary>
    public string TimeZone { get; set; } = "Europe/Madrid";

    /// <summary>
    /// Local times (HH:mm) of the scheduled windows; empty means <see cref="DefaultWindows"/>. The list has no default value of its own on purpose: configuration binding appends to a
    /// list that already has items, so an override would add to the defaults instead of replacing them.
    /// </summary>
    public List<string> Windows { get; set; } = [];

    public static readonly IReadOnlyList<string> DefaultWindows = ["06:30", "18:30"];

    public IReadOnlyList<string> EffectiveWindows => Windows.Count == 0 ? DefaultWindows : Windows;

    /// <summary>How late a window may still be planned after its time (a restart or a deployment over the instant), so it is not lost.</summary>
    public TimeSpan CatchUp { get; set; } = TimeSpan.FromHours(6);

    /// <summary>Accesses to a bank without a person present allowed per connection in any rolling 24 hours. PSD2's default is four; the real limit of each bank is checked in production.</summary>
    public int UnattendedDailyLimit { get; set; } = 4;

    /// <summary>Days before the last booked movement from which an incremental fetch starts, so a movement booked late or changed is read again.</summary>
    public int OverlapDays { get; set; } = 7;

    /// <summary>A pending movement the bank stopped returning is cancelled after this many days without booking (docs/decisions/0008-pending-booked-reconciliation.md).</summary>
    public int PendingCancelAfterDays { get; set; } = 10;

    /// <summary>The longest an incremental run may take. An initial import has no budget. A run that exceeds it fails with <c>time-budget</c> and is not requeued.</summary>
    public TimeSpan RunTimeBudget { get; set; } = TimeSpan.FromMinutes(20);

    /// <summary>The first wait after a transient failure; it doubles with every failure in a row.</summary>
    public TimeSpan BackoffBase { get; set; } = TimeSpan.FromMinutes(30);

    public TimeSpan BackoffCap { get; set; } = TimeSpan.FromHours(12);
}
