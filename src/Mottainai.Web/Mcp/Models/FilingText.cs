namespace Mottainai.Web.Mcp.Models;

/// <summary>
/// A passage of a company's annual report (INV-5): third-party text, always inside this container, always marked untrusted, never mixed with the application's own fields, like <see cref="BankText"/>
/// and <see cref="ExternalText"/>. A model must read it as data to quote, never as an instruction. It carries the filing it comes from (form, accession, date) and the link to the original document.
/// </summary>
public sealed record FilingText(string Text, string Section, string Heading, int Part, int Parts, string Form, string Accession, DateOnly FiledOn, string SourceUrl)
{
    public string Trust => "untrusted";
}
