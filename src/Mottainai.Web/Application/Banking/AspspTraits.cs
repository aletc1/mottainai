namespace Mottainai.Web.Application.Banking;

/// <summary>What is known about how a given bank behaves. Defaults describe a well-behaved bank.</summary>
public sealed record AspspTraits(bool LongestStrategyIsReliable = true);
