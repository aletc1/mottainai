namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>Why a company stopped at a stage: whether it lacks a figure or fails the rule, the rule's name and the value that failed it (when there is one). Internal to the engine.</summary>
internal sealed record Failure(FunnelReason Reason, string Rule, string? Value);
