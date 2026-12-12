namespace Mottainai.Web.Controllers.Requests;

/// <summary>Give <c>name</c> (under <c>parentId</c>) or <c>path</c> ("Housekeeping/Taxes", created from <c>parentId</c> down), not both.</summary>
public sealed record CreateNodeRequest(Guid? ParentId, string? Name, string? Path, string? Kind, string? Nature, string? Color);
