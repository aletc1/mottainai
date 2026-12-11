namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>One Enable Banking application (a "connector"): its id and where its private key lives.</summary>
public sealed class EnableBankingAppOptions
{
    /// <summary>Local name used in URLs and folders (for example <c>sandbox</c> or <c>alex-1</c>).</summary>
    public string Name { get; set; } = "";

    /// <summary>Application id; it is the <c>kid</c> of every JWT.</summary>
    public string AppId { get; set; } = "";

    /// <summary>PEM file with the RSA private key. A leading <c>~/</c> is expanded. The key never enters the repository.</summary>
    public string PrivateKeyPath { get; set; } = "";

    public EnableBankingEnvironment Environment { get; set; }
}
