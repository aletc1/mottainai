namespace Mottainai.Web.Hosting;

/// <summary>JSON error bodies for the API. The <c>title</c> is a stable technical code the SPA can translate; never free text and never data.</summary>
public static class ProblemResponses
{
    public static Task WriteAsync(HttpContext context, int status, string code) =>
        Results.Problem(statusCode: status, title: code).ExecuteAsync(context);
}
