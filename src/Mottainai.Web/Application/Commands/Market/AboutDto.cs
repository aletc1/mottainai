namespace Mottainai.Web.Application.Commands.Market;

/// <summary>The "About" text. A Wikipedia text is CC BY-SA: <c>SourceUrl</c> and <c>Licence</c> must be shown with it.</summary>
public sealed record AboutDto(string Title, string Text, string Language, string SourceUrl, string Licence, DateTimeOffset FetchedAt);
