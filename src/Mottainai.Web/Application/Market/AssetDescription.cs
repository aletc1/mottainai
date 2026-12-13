namespace Mottainai.Web.Application.Market;

/// <summary>A summary taken from Wikipedia (CC BY-SA): the page it comes from is always shown with it.</summary>
public sealed record AssetDescription(string Language, string Title, string Text, string SourceUrl, string? WikidataId);
