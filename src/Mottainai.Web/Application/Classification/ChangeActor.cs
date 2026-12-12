using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>Who asks for a change and through which door. The controllers pass <see cref="ChangeOrigin.Ui"/>; the MCP server of S9 passes <see cref="ChangeOrigin.Mcp"/>; the post-sync hook is the system.</summary>
public sealed record ChangeActor(Guid? UserId, ChangeOrigin Origin);
