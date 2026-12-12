namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>The node asked for, and which nodes this call had to create (the ancestors of a path that did not exist yet). <c>Created</c> is false when the node was already there.</summary>
public sealed record CreatedNodeDto(Guid Id, string Path, bool Created, IReadOnlyList<Guid> CreatedIds);
