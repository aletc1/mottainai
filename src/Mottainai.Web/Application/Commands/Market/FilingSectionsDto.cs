namespace Mottainai.Web.Application.Commands.Market;

/// <summary>The filing the text comes from: who published it, the form, the accession, the dates and the link to the original document.</summary>
public sealed record FilingRefDto(string Source, string Form, string Accession, DateOnly FiledOn, DateOnly PeriodEnd, string Url);

/// <summary>One section of the stored filing.</summary>
public sealed record FilingSectionInfoDto(string Key, string Heading, int EstimatedTokens, int Parts);

/// <summary>A passage of text: a part of a section or a search hit. Third-party text: the MCP layer marks it untrusted.</summary>
public sealed record FilingPassageDto(string SectionKey, string Heading, int Part, int Parts, string Text, int EstimatedTokens);

/// <summary><c>Mode</c> is <c>list</c>, <c>section</c> or <c>search</c>. The sections are always listed, so a caller can see what else there is.</summary>
public sealed record FilingSectionsDto(string Key, string Name, string Mode, FilingRefDto Filing, IReadOnlyList<FilingSectionInfoDto> Sections, IReadOnlyList<FilingPassageDto> Passages);
