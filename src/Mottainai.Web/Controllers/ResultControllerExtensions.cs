using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Controllers;

public static class ResultControllerExtensions
{
    /// <summary>Maps a failed <see cref="Result"/> to a problem+json response whose <c>title</c> is the technical code.</summary>
    public static ObjectResult ToProblem(this ControllerBase controller, Result result)
    {
        var status = result.Kind switch
        {
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            ErrorKind.Invalid => StatusCodes.Status400BadRequest,
            ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
            ErrorKind.Unavailable => StatusCodes.Status502BadGateway,
            _ => StatusCodes.Status500InternalServerError,
        };

        return controller.Problem(statusCode: status, title: result.Code);
    }
}
