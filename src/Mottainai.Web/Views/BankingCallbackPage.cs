using System.Globalization;
using System.Net;
using System.Text;

namespace Mottainai.Web.Views;

/// <summary>Renders the development-only page shown after the bank redirects back to <c>/banking/callback</c>.</summary>
public static class BankingCallbackPage
{
    /// <summary>Builds the HTML page from label/value rows. Every value is HTML-encoded: some come from the query string.</summary>
    public static string Render(IReadOnlyList<KeyValuePair<string, string>> rows)
    {
        var list = new StringBuilder();
        foreach (var (label, value) in rows)
        {
            list.Append(CultureInfo.InvariantCulture, $"<dt>{WebUtility.HtmlEncode(label)}</dt><dd>{WebUtility.HtmlEncode(value)}</dd>");
        }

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
              <p>Development only. Counts and codes only: the downloaded data stays on disk.</p>
              <dl>{{list}}</dl>
            </body>
            </html>
            """;
    }
}
