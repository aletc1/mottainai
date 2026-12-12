using System.Text.Json;
using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Infrastructure.EnableBanking.Mapping;

/// <summary>Pure functions for the connector, bank list, authorisation and session answers. A shape that cannot be read throws <see cref="FormatException"/>.</summary>
public static class EnableBankingSessionMapper
{
    public static ConnectorInfo MapApplication(JsonElement root) => new(
        Active: root.TryGetProperty("active", out var active) && active.ValueKind == JsonValueKind.True,
        Environment: root.Str("environment"),
        RedirectUrls: Strings(root, "redirect_urls"),
        Countries: Strings(root, "countries"));

    public static IReadOnlyList<AspspInfo> MapAspsps(JsonElement root)
    {
        if (root.Arr("aspsps") is not { } items)
        {
            throw new FormatException("The response has no aspsps array.");
        }

        var result = new List<AspspInfo>();
        foreach (var item in items.EnumerateArray())
        {
            var name = item.Str("name") ?? throw new FormatException("A bank has no name.");
            var country = item.Str("country") ?? throw new FormatException("A bank has no country.");
            TimeSpan? validity = item.TryGetProperty("maximum_consent_validity", out var seconds) && seconds.ValueKind == JsonValueKind.Number && seconds.TryGetInt64(out var value)
                ? TimeSpan.FromSeconds(value)
                : null;

            // A logo is shown in the bank picker as an image: only an https address is kept.
            var logo = item.Str("logo") is { } address && address.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? address : null;

            result.Add(new AspspInfo(new AspspRef(name, country), validity, Strings(item, "psu_types"), Strings(item, "required_psu_headers"), logo));
        }

        return result;
    }

    public static AuthorisationStarted MapAuthorisation(JsonElement root) => new(
        root.Str("url") ?? throw new FormatException("The authorisation has no url."),
        root.Str("authorization_id") ?? throw new FormatException("The authorisation has no id."));

    public static BankSession MapSession(JsonElement root, string rawJson)
    {
        var accounts = new List<SessionAccountRef>();
        foreach (var account in root.Arr("accounts")?.EnumerateArray() ?? [])
        {
            // POST /sessions returns full accounts; the uid is the handle every later call needs.
            accounts.Add(new SessionAccountRef(
                account.Str("uid") ?? throw new FormatException("A session account has no uid."),
                MappingText.NullIfBlank(account.Str("identification_hash")),
                MappingText.NullIfBlank(account.Str("cash_account_type")),
                MappingText.NullIfBlank(account.Str("currency")),
                MappingText.Clean(account.Str("product"))));
        }

        var aspsp = root.Obj("aspsp") is { } bank && bank.Str("name") is { } name && bank.Str("country") is { } country ? new AspspRef(name, country) : null;

        return new BankSession(
            root.Str("session_id") ?? throw new FormatException("The session has no id."),
            aspsp,
            root.Str("psu_type"),
            root.Obj("access")?.Instant("valid_until"),
            accounts,
            rawJson);
    }

    public static BankSessionStatus MapSessionStatus(JsonElement root)
    {
        var providerStatus = root.Str("status") ?? throw new FormatException("The session has no status.");
        var state = providerStatus switch
        {
            "AUTHORIZED" => BankSessionState.Authorized,
            "PENDING_AUTHORIZATION" => BankSessionState.PendingAuthorization,
            "EXPIRED" => BankSessionState.Expired,
            "REVOKED" => BankSessionState.Revoked,
            "CLOSED" => BankSessionState.Closed,
            "CANCELLED" => BankSessionState.Cancelled,
            "INVALID" => BankSessionState.Invalid,
            _ => BankSessionState.Other,
        };

        // GET /sessions/{id} lists the accounts as bare uuids and, next to them, accounts_data with each uid and its stable identification hash.
        var accounts = new List<SessionAccountRef>();
        foreach (var data in root.Arr("accounts_data")?.EnumerateArray() ?? [])
        {
            accounts.Add(new SessionAccountRef(
                data.Str("uid") ?? throw new FormatException("A session account has no uid."),
                MappingText.NullIfBlank(data.Str("identification_hash")),
                null,
                null,
                null));
        }

        return new BankSessionStatus(state, providerStatus, root.Obj("access")?.Instant("valid_until"), accounts);
    }

    private static List<string> Strings(JsonElement element, string name) =>
        element.Arr(name)?.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToList() ?? [];
}
