using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking.Sync;

namespace Mottainai.Web.Infrastructure.Banking.Sync;

public sealed class SyncSettings(IOptions<SyncOptions> options) : ISyncSettings
{
    public int OverlapDays => Math.Max(1, options.Value.OverlapDays);

    public int PendingCancelAfterDays => Math.Max(1, options.Value.PendingCancelAfterDays);

    public int UnattendedDailyLimit => Math.Max(1, options.Value.UnattendedDailyLimit);

    public TimeSpan BackoffBase => options.Value.BackoffBase;

    public TimeSpan BackoffCap => options.Value.BackoffCap;
}
