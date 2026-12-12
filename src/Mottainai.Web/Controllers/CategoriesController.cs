using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers;

/// <summary>The family's category tree: one category per movement, so totals never double count.</summary>
[Route("api/categories")]
public sealed class CategoriesController(IMediator mediator) : TreeControllerBase(mediator, TreeKind.Category);
