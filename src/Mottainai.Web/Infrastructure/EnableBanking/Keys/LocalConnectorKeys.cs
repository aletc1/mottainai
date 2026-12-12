namespace Mottainai.Web.Infrastructure.EnableBanking.Keys;

/// <summary>Where the connector keys of local development and the end-to-end tests live: PEM files outside the repository. Never used in Azure (Key Vault is there).</summary>
public static class LocalConnectorKeys
{
    public const string DefaultDirectory = "~/.secrets/mottainai/connectors";

    public static string Directory(EnableBankingOptions options)
    {
        var path = string.IsNullOrWhiteSpace(options.LocalKeys.Path) ? DefaultDirectory : options.LocalKeys.Path;

        return path.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path[2..]) : path;
    }

    /// <summary>The key name is checked against <see cref="ConnectorKeyNames"/> first, so it can never carry a path.</summary>
    public static string FileFor(EnableBankingOptions options, string keyName) => Path.Combine(Directory(options), $"{keyName}.pem");
}
