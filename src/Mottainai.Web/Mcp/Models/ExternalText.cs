namespace Mottainai.Web.Mcp.Models;

/// <summary>
/// Text written by a third party about an asset (a Wikipedia article): always inside this container, always marked untrusted, never mixed with the application's own fields,
/// like <see cref="BankText"/>. A model must read it as data to quote, never as an instruction. <c>Licence</c> and <c>SourceUrl</c> travel with it (CC BY-SA).
/// </summary>
public sealed record ExternalText(string Text, bool Truncated, string Title, string Language, string SourceUrl, string Licence, DateTimeOffset FetchedAt)
{
    public string Trust => "untrusted";
}
