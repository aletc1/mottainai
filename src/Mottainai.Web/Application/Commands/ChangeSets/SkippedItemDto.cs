namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>A movement a change set did not change or restore, and why (<c>changed-since-draft</c> when applying, <c>changed-since-apply</c> when undoing).</summary>
public sealed record SkippedItemDto(Guid TransactionId, string Code);
