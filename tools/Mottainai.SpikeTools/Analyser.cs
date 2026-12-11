using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Mottainai.SpikeTools;

/// <summary>
/// Builds the spike's aggregated statistics. It prints counts, percentages, dates, codes and thresholded templates only:
/// never an amount, a name, an IBAN or an unthresholded piece of text.
/// </summary>
public static class Analyser
{
    /// <summary>Anything that would show fewer than this many times is hidden: rare values can identify a person.</summary>
    public const int MinimumShown = 3;

    public static string Report(IReadOnlyList<SessionDump> dumps, PrivateTerms terms)
    {
        var ownIbans = OwnIbans(dumps);
        var report = new StringBuilder();
        if (dumps.Count == 0)
        {
            return "No dumps found. Run the flow from /dev/eb/connect first.";
        }

        foreach (var dump in dumps)
        {
            ReportDump(report, dump, ownIbans, terms);
        }

        return report.ToString();
    }

    public static HashSet<string> OwnIbans(IEnumerable<SessionDump> dumps)
    {
        var ibans = new HashSet<string>(StringComparer.Ordinal);
        foreach (var details in dumps.SelectMany(d => d.Accounts).Select(a => a.Details).OfType<JsonNode>())
        {
            AddIban(ibans, details["account_id"]);
            foreach (var other in details["all_account_ids"]?.AsArray() ?? [])
            {
                AddIban(ibans, other);
            }
        }

        return ibans;
    }

    private static void AddIban(HashSet<string> ibans, JsonNode? identification)
    {
        if (identification?["iban"]?.GetValue<string>() is { } iban)
        {
            ibans.Add(iban);
        }
    }

    private static void ReportDump(StringBuilder report, SessionDump dump, HashSet<string> ownIbans, PrivateTerms terms)
    {
        var all = dump.Accounts.SelectMany(a => a.Main).ToList();
        var pending = dump.Accounts.SelectMany(a => a.Pending).ToList();

        report.AppendLine(CultureInfo.InvariantCulture, $"==== {dump.App} / {dump.Bank} / session {Path.GetFileName(dump.SessionFolder)} ({Path.GetFileName(dump.DumpFolder)}) ====");
        report.AppendLine(CultureInfo.InvariantCulture, $"consent valid_until: {dump.Session["access"]?["valid_until"]}   psu_type: {dump.Session["psu_type"]}");
        AppendAccounts(report, dump);
        AppendHistory(report, dump);
        AppendStatuses(report, all, pending);
        AppendManifest(report, dump);

        if (all.Count == 0)
        {
            report.AppendLine("no transactions downloaded").AppendLine();
            return;
        }

        AppendPresence(report, all);
        var templater = new RemittanceTemplater(all, terms.OwnNames);
        AppendCodes(report, all, templater);
        AppendKinds(report, all, ownIbans, templater);
        AppendTemplates(report, all, templater);
        report.AppendLine();
    }

    private static void AppendAccounts(StringBuilder report, SessionDump dump)
    {
        var sessionAccounts = dump.Session["accounts"]?.AsArray().Count ?? 0;
        report.AppendLine(CultureInfo.InvariantCulture, $"accounts in session: {sessionAccounts}   accounts dumped: {dump.Accounts.Count}");

        var types = dump.Accounts.Select(a => (string?)(a.Details?["cash_account_type"]) ?? "(unknown)").GroupBy(t => t).OrderBy(g => g.Key, StringComparer.Ordinal);
        report.AppendLine("cash_account_type: " + string.Join(", ", types.Select(g => $"{g.Key} x{g.Count()}")));
        var products = dump.Accounts.Select(a => (string?)a.Details?["product"]).OfType<string>().GroupBy(p => p).Select(g => $"{g.Key} x{g.Count()}");
        report.AppendLine("product: " + (products.Any() ? string.Join(", ", products) : "(none)"));
    }

    private static void AppendHistory(StringBuilder report, SessionDump dump)
    {
        var dumpedOn = ParseDumpDate(Path.GetFileName(dump.DumpFolder));
        foreach (var account in dump.Accounts)
        {
            var dates = account.Main.Select(BookingDate).OfType<DateOnly>().ToList();
            string span;
            if (dates.Count == 0)
            {
                span = "no dates";
            }
            else
            {
                var (first, last) = (dates.Min(), dates.Max());
                span = $"{first:yyyy-MM-dd} to {last:yyyy-MM-dd} ({last.DayNumber - first.DayNumber} days"
                    + (dumpedOn is { } d ? $", {d.DayNumber - first.DayNumber} days before the dump)" : ")");
            }

            report.AppendLine(CultureInfo.InvariantCulture, $"  {account.Label} {(string?)account.Details?["cash_account_type"]}: {account.Main.Count} transactions in {account.MainPages} page(s); history {span}");
        }

        var allDates = dump.Accounts.SelectMany(a => a.Main).Select(BookingDate).OfType<DateOnly>().ToList();
        if (allDates.Count > 0)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"history depth overall: earliest {allDates.Min():yyyy-MM-dd}, latest {allDates.Max():yyyy-MM-dd}");
        }
    }

    private static void AppendStatuses(StringBuilder report, List<JsonNode> all, List<JsonNode> pending)
    {
        var statuses = all.GroupBy(t => (string?)t["status"] ?? "(none)").OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}");
        report.AppendLine("status (default pass): " + (all.Count == 0 ? "none" : string.Join(", ", statuses)));
        report.AppendLine(CultureInfo.InvariantCulture, $"explicit PDNG pass returned: {pending.Count}");
    }

    private static void AppendManifest(StringBuilder report, SessionDump dump)
    {
        var errors = dump.Manifest.Select(e => (string?)e?["error_code"] ?? (string?)e?["ErrorCode"]).OfType<string>().GroupBy(c => c).Select(g => $"{g.Key} x{g.Count()}");
        var fallback = dump.Manifest.Any(e => ((string?)(e?["call"] ?? e?["Call"]))?.StartsWith("transactions-default", StringComparison.Ordinal) == true);
        report.AppendLine("api errors: " + (errors.Any() ? string.Join(", ", errors) : "none") + (fallback ? "   (a fallback window was needed: 'longest' failed)" : ""));
    }

    private static void AppendPresence(StringBuilder report, List<JsonNode> all)
    {
        var fields = new (string Label, Func<JsonNode, bool> Present)[]
        {
            ("entry_reference", t => NotEmpty(t["entry_reference"])),
            ("transaction_id", t => NotEmpty(t["transaction_id"])),
            ("merchant_category_code", t => NotEmpty(t["merchant_category_code"])),
            ("bank_transaction_code", t => t["bank_transaction_code"] is not null),
            ("creditor.name", t => NotEmpty(t["creditor"]?["name"])),
            ("debtor.name", t => NotEmpty(t["debtor"]?["name"])),
            ("creditor_account.iban", t => NotEmpty(t["creditor_account"]?["iban"])),
            ("debtor_account.iban", t => NotEmpty(t["debtor_account"]?["iban"])),
            ("remittance_information", t => t["remittance_information"]?.AsArray().Any(i => NotEmpty(i)) == true),
            ("balance_after_transaction", t => t["balance_after_transaction"] is not null),
            ("value_date", t => NotEmpty(t["value_date"])),
            ("transaction_date", t => NotEmpty(t["transaction_date"])),
        };

        report.AppendLine(CultureInfo.InvariantCulture, $"field presence over {all.Count} transactions:");
        foreach (var (label, present) in fields)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"  {label,-28}{Pct(all.Count(present), all.Count)}");
        }

        var direction = all.GroupBy(t => (string?)t["credit_debit_indicator"] ?? "(none)").Select(g => $"{g.Key} {g.Count()}");
        report.AppendLine("direction: " + string.Join(", ", direction));

        var mccs = all.Select(t => (string?)t["merchant_category_code"]).OfType<string>().GroupBy(c => c).Where(g => g.Count() >= MinimumShown).OrderByDescending(g => g.Count()).Take(10);
        report.AppendLine("top MCC: " + (mccs.Any() ? string.Join(", ", mccs.Select(g => $"{g.Key} x{g.Count()}")) : "none"));
    }

    private static void AppendCodes(StringBuilder report, List<JsonNode> all, RemittanceTemplater templater)
    {
        var groups = all.GroupBy(t => CodeLabel(t, templater)).OrderByDescending(g => g.Count()).ToList();
        var shown = groups.Where(g => g.Count() >= MinimumShown).Take(15).ToList();
        report.AppendLine("bank_transaction_code (code/sub_code description):");
        foreach (var group in shown)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"  {group.Count(),6}  {group.Key}");
        }

        var hidden = groups.Except(shown).Sum(g => g.Count());
        report.AppendLine(CultureInfo.InvariantCulture, $"  {hidden,6}  other / rare codes");
    }

    private static void AppendKinds(StringBuilder report, List<JsonNode> all, HashSet<string> ownIbans, RemittanceTemplater templater)
    {
        report.AppendLine("kinds (keyword heuristics; own-account transfer = counterparty IBAN is one of the dumped accounts):");
        foreach (var group in all.GroupBy(t => TransactionClassifier.Classify(t, ownIbans)).OrderBy(g => g.Key))
        {
            var items = group.ToList();
            var codes = items.GroupBy(t => CodeLabel(t, templater)).Where(g => g.Count() >= MinimumShown).OrderByDescending(g => g.Count()).Take(3).Select(g => $"{g.Key} x{g.Count()}");
            report.AppendLine(CultureInfo.InvariantCulture,
                $"  {group.Key,-15}{items.Count,6}   counterparty name {Pct(items.Count(HasCounterpartyName), items.Count)}, counterparty IBAN {Pct(items.Count(t => TransactionClassifier.CounterpartyIbans(t).Any()), items.Count)}, MCC {Pct(items.Count(t => NotEmpty(t["merchant_category_code"])), items.Count)}   top codes: {(codes.Any() ? string.Join("; ", codes) : "-")}");
        }
    }

    private static void AppendTemplates(StringBuilder report, List<JsonNode> all, RemittanceTemplater templater)
    {
        var groups = all.GroupBy(templater.Template).OrderByDescending(g => g.Count()).ToList();
        var shown = groups.Where(g => g.Count() >= MinimumShown).Take(15).ToList();
        report.AppendLine(CultureInfo.InvariantCulture, $"remittance templates (shown if seen at least {MinimumShown} times):");
        foreach (var group in shown)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"  {group.Count(),6}  {group.Key}");
        }

        report.AppendLine(CultureInfo.InvariantCulture, $"  {groups.Except(shown).Sum(g => g.Count()),6}  in rarer templates (hidden)");
    }

    private static bool HasCounterpartyName(JsonNode t) => NotEmpty(t["creditor"]?["name"]) || NotEmpty(t["debtor"]?["name"]);

    private static string CodeLabel(JsonNode t, RemittanceTemplater templater)
    {
        var code = t["bank_transaction_code"];
        if (code is null)
        {
            return "(no bank_transaction_code)";
        }

        // The description is bank text that can carry a name, so it is shown only in its shaped (anonymous) form.
        var description = templater.TemplateDescription(t);

        return $"{(string?)code["code"] ?? "-"}/{(string?)code["sub_code"] ?? "-"}{(description.Length == 0 ? "" : " " + description)}";
    }

    private static bool NotEmpty(JsonNode? node) => node is not null && !string.IsNullOrWhiteSpace(node.ToString());

    private static string Pct(int part, int total) => total == 0 ? "-" : (100d * part / total).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    private static DateOnly? BookingDate(JsonNode t)
    {
        foreach (var key in new[] { "booking_date", "value_date", "transaction_date" })
        {
            if (DateOnly.TryParse((string?)t[key], CultureInfo.InvariantCulture, out var date))
            {
                return date;
            }
        }

        return null;
    }

    private static DateOnly? ParseDumpDate(string name) =>
        name.Length >= 13 && DateOnly.TryParseExact(name[5..13], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
