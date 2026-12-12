namespace Mottainai.Web.Controllers.Requests;

/// <summary>A null <c>parentId</c> moves the node to the top level.</summary>
public sealed record MoveNodeRequest(Guid? ParentId);
