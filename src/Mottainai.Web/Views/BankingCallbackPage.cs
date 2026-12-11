using System.Net;

namespace Mottainai.Web.Views;

/// <summary>Renders the development-only page shown after the bank redirects back to <c>/banking/callback</c>.</summary>
public static class BankingCallbackPage
{
    /// <summary>Builds the HTML page. Every value is HTML-encoded: it comes straight from the query string.</summary>
    public static string Render(string? code, string? state, string? error)
    {
        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>Banking callback (development)</title>
              <style>
                body { font-family: system-ui, sans-serif; max-width: 40rem; margin: 3rem auto; padding: 0 1rem; }
                dt { font-weight: 600; margin-top: 1rem; }
                dd { margin: 0.25rem 0 0; font-family: ui-monospace, monospace; word-break: break-all; }
              </style>
            </head>
            <body>
              <h1>Banking callback</h1>
              <p>Development only. These are the query parameters received from the bank redirect.</p>
              <dl>
                <dt>code</dt><dd id="code">{{Format(code)}}</dd>
                <dt>state</dt><dd id="state">{{Format(state)}}</dd>
                <dt>error</dt><dd id="error">{{Format(error)}}</dd>
              </dl>
            </body>
            </html>
            """;
    }

    private static string Format(string? value) =>
        string.IsNullOrEmpty(value) ? "(not provided)" : WebUtility.HtmlEncode(value);
}
