namespace Mottainai.Web.Application.Market.Official;

/// <summary>A passage of a stored filing that matches a search: the section and part it is in (the part number is the one reading that section would use), and the excerpt around the words.</summary>
public sealed record FilingMatch(string SectionKey, string Heading, int Part, int Parts, string Excerpt, int Score);
