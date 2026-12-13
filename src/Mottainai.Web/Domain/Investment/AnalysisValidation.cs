namespace Mottainai.Web.Domain.Investment;

/// <summary>The outcome of checking an analysis: the cleaned sections, or a stable code and (for the model's own mistakes) the name it used.</summary>
public sealed record AnalysisValidation(IReadOnlyDictionary<string, string>? Sections, string? Code, string? Detail)
{
    public bool IsValid => Code is null;

    public static AnalysisValidation Ok(IReadOnlyDictionary<string, string> sections) => new(sections, null, null);

    public static AnalysisValidation Fail(string code, string? detail = null) => new(null, code, detail);
}
