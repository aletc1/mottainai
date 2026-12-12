using System.Text.RegularExpressions;

namespace Mottainai.Web.Infrastructure.EnableBanking.Keys;

/// <summary>
/// Names of the Key Vault certificates (and their keys) of connectors: <c>eb-</c> and the connector id, so every connector has its own and a name is never reused
/// (purge protection keeps a deleted name for 90 days). The prefix is also what <c>DeleteAsync</c> insists on, so it can never remove another certificate of the vault.
/// </summary>
public static partial class ConnectorKeyNames
{
    public const string Prefix = "eb-";

    public static string For(Guid connectorId) => $"{Prefix}{connectorId:N}";

    public static bool IsConnectorKey(string name) => ConnectorName().IsMatch(name);

    [GeneratedRegex(@"\Aeb-[0-9a-zA-Z-]{1,100}\z")]
    private static partial Regex ConnectorName();
}
