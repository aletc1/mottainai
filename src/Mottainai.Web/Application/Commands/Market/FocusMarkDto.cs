namespace Mottainai.Web.Application.Commands.Market;

/// <summary>The stock is in the latest run's global list "En el foco" at this place (the list's own rank, after the cap per sector, not the global rank). <c>RunId</c> names the run so a link can open that week.</summary>
public sealed record FocusMarkDto(int Rank, Guid RunId);
