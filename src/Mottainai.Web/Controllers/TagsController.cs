using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers;

/// <summary>The family's tag tree: a movement can carry several tags, so the totals of two tags can overlap.</summary>
[Route("api/tags")]
public sealed class TagsController(IMediator mediator) : TreeControllerBase(mediator, TreeKind.Tag);
