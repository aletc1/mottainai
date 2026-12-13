namespace Mottainai.Web.Application.Market;

/// <summary>Records the outcome of every call to a source, so an operator sees when one breaks. Codes only, never a response.</summary>
public interface IMarketSourceHealth
{
    void Record(string source, bool success, string? code);

    IReadOnlyList<SourceHealthSnapshot> Snapshot();
}
