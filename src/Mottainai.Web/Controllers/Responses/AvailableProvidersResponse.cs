namespace Mottainai.Web.Controllers.Responses;

public sealed record AvailableProvidersResponse(IReadOnlyList<string> Providers);
