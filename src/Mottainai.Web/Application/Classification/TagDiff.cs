namespace Mottainai.Web.Application.Classification;

public sealed record TagDiff(Guid TagId, int Added, int Removed);
