namespace Mottainai.Web.Application.Market.Official;

/// <summary>One section cut from a filing's text: a stable key (<c>item-1a</c>), the heading line as written and the section's text.</summary>
public sealed record FilingSectionCut(string Key, string Heading, string Text);
