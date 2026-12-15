using Mottainai.Web.Application.Commands.Market.Checks;
using Mottainai.Web.Application.Market.Checks;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>The warning checks in /admin: the thresholds and their version, the risk-free reference, the latest runs, how many stocks are at each level per check and region, and where the data is missing.</summary>
public sealed record ChecksAdminDto(
    CheckParameters Parameters,
    string ParamsHash,
    int? ParamsVersion,
    bool ParamsChanged,
    CheckReferenceDto? Reference,
    IReadOnlyList<CheckReferenceDto> PreviousReferences,
    IReadOnlyList<ChecksAdminRunDto> Runs,
    IReadOnlyList<ChecksAdminCountDto> Counts,
    IReadOnlyList<ChecksAdminReasonDto> NoDataReasons,
    IReadOnlyList<ChecksAdminAffectedDto> MostAffected);

public sealed record ChecksAdminRunDto(Guid Id, DateTimeOffset AsOf, int ParamsVersion, int Evaluated, int Changed, int DurationMs, Guid? FunnelRun);

public sealed record ChecksAdminCountDto(string Check, string? Region, string Level, int Count);

public sealed record ChecksAdminReasonDto(string Check, string Reason, int Count);

public sealed record ChecksAdminAffectedDto(string Key, string Name, string? Region, int NoDataChecks, IReadOnlyList<string> Checks);
