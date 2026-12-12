namespace Mottainai.Web.Application.Banking;

/// <summary>A transaction of a page that could not be mapped. <paramref name="Reason"/> is a technical code, never data from the item.</summary>
public sealed record SkippedItem(int Index, string Reason);
