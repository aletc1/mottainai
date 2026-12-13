namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// One category of the explorer. <paramref name="Net"/> is the signed total of the node and everything below it (credits positive), <paramref name="OwnNet"/> only what sits directly on it. The uncategorised part has
/// <paramref name="Kind"/> <c>Uncategorised</c> and also reports its <paramref name="Credits"/> and <paramref name="Debits"/>, because it counts by sign. <paramref name="Nature"/> is the effective one.
/// </summary>
public sealed record BreakdownNodeDto(
    Guid? Id,
    Guid? ParentId,
    string Name,
    string? Color,
    string Kind,
    string? Nature,
    decimal Net,
    decimal OwnNet,
    int Count,
    int OwnCount,
    decimal Credits,
    decimal Debits);
