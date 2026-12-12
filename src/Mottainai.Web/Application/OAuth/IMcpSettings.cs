namespace Mottainai.Web.Application.OAuth;

public interface IMcpSettings
{
    /// <summary>The kill switch (<c>Mcp:Enabled</c>).</summary>
    bool Enabled { get; }

    /// <summary>The OAuth issuer, repeated in the <c>iss</c> parameter of a denial (RFC 9207).</summary>
    string Issuer { get; }
}
