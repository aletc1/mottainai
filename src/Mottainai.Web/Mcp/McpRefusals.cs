using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Mcp;

/// <summary>
/// A refusal in words a model can act on. The application answers with a stable technical code; this turns it into what to do next, never echoing input or
/// internals. Anything not listed gets a generic line with the code, which a test prevents for every code the tools can reach.
/// </summary>
public static class McpRefusals
{
    public static readonly IReadOnlyDictionary<string, string> Messages = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // Lookups
        ["transaction-not-found"] = "That movement does not exist. Use search_transactions to find its id.",
        ["node-not-found"] = "That category or tag does not exist. Use get_category_tree or get_tag_tree to see the paths and ids.",
        ["category-not-found"] = "That category does not exist or was archived. Use get_category_tree to see the paths.",
        ["tag-not-found"] = "That tag does not exist or was archived. Use get_tag_tree to see the paths.",
        ["path-not-found"] = "That path does not exist. Create it first with create_category or create_tag, or check get_category_tree / get_tag_tree.",
        ["parent-not-found"] = "The parent does not exist. Check its path with get_category_tree or get_tag_tree.",
        ["rule-not-found"] = "That rule does not exist. Use list_rules to see the ids.",
        ["change-set-not-found"] = "That change set does not exist. Use list_change_sets to see the ids.",
        ["account-not-found"] = "That account does not exist. Use list_accounts to see the ids.",
        ["transaction-has-no-iban"] = "That movement has no counterparty IBAN to build a rule condition on.",

        // Filters and arguments
        ["invalid-filter"] = "The filter is not valid: check the dates (from must not be after to), the amounts (min must not exceed max), sign (debit or credit), the text (at most 100 characters), and do not combine a category with uncategorised.",
        ["invalid-status"] = "Unknown status. Use Booked, Pending, Superseded or Cancelled.",
        ["invalid-movement-type"] = "Unknown movement type. Use Income, Expense, InternalTransfer, Refund, Saving or DebtPayment.",
        ["invalid-flag"] = "Unknown flag. Only missingFromSource is supported.",
        ["invalid-sort"] = "Unknown sort. Use date or amount.",
        ["invalid-granularity"] = "Granularity must be month or year.",
        ["range-too-long"] = "That period would have too many buckets. Use year granularity or a shorter range.",
        ["invalid-month"] = "The month must look like 2026-03.",
        ["invalid-outcome"] = "Unknown outcome. Use Pending, Applied, Skipped, Undone or UndoSkipped.",
        ["invalid-selection"] = "Give either transactionIds or a filter, not both and not neither.",
        ["invalid-change"] = "State what to change: a category, a movement type, tags to add or remove, or resetToAutomatic (which cannot be combined with a category or type).",
        ["nothing-to-change"] = "Nothing would change: every selected movement already has that classification, or is locked by a person.",

        // Rules
        ["invalid-rule"] = "The rule is not valid. Use preview_rule to see which part is wrong.",
        ["invalid-json"] = "The rule document is not valid JSON.",
        ["invalid-value"] = "A value in the rule has the wrong type.",
        ["unknown-property"] = "The rule has a property it does not know.",
        ["no-actions"] = "A rule needs at least one action (setCategoryPath, addTagPaths or setMovementType).",
        ["group-required"] = "The rule conditions must be a group: {\"all\": [...]} or {\"any\": [...]}.",
        ["invalid-group"] = "A condition group must have exactly one of all or any.",
        ["empty-group"] = "A condition group cannot be empty.",
        ["too-deep"] = "The conditions nest too deeply (at most 3 levels).",
        ["too-many-conditions"] = "The rule has too many conditions (at most 50).",
        ["field-required"] = "A condition needs a field.",
        ["operator-required"] = "A condition needs an operator.",
        ["value-required"] = "A condition needs a value.",
        ["unknown-field"] = "A condition uses a field the rules do not know.",
        ["unknown-operator"] = "A condition uses an operator that is not valid for its field.",
        ["regex-invalid"] = "A regular expression is not valid.",
        ["regex-too-long"] = "A regular expression is too long (at most 200 characters).",
        ["regex-unsupported"] = "A regular expression uses something that is not supported (backreferences and lookaround are not).",
        ["iban-not-hashed"] = "A stored IBAN must be given as {\"iban\": \"...\"} or {\"fromTransaction\": \"<id>\"}.",
        ["invalid-iban"] = "That IBAN is not valid.",
        ["invalid-iban-hash"] = "That stored IBAN condition is malformed. Give the IBAN again.",
        ["rule-changed"] = "Someone changed the rule at the same time. Read it again with get_rule and retry.",

        // Market information and analyses (INV-2)
        ["instrument-not-found"] = "That asset does not exist, or has no data of that kind. Use search_instruments to find its key.",
        ["not-a-company"] = "Annual accounts exist only for stocks. Use get_instrument for this asset, or search_instruments with type stock.",
        ["no-filing"] = "No annual report is stored for this company. Only stocks linked to a US company that files a 10-K, or to a European company that files in ESEF, have one (Germany and Switzerland are not on the register yet); use get_fundamentals for its accounts.",
        ["section-not-found"] = "That section is not in the report. Call get_filing_sections with the key only to list the sections it has.",
        ["invalid-part"] = "part must be 1 or more and at most the number of parts the section has (the section list says how many).",
        ["invalid-query"] = "The query needs at least one word of three letters or more, and at most 200 characters.",
        ["invalid-range"] = "Unknown range. Use 1M, 6M, 1Y, 5Y or MAX.",
        ["intraday-not-available"] = "Intraday prices are not available to tools. Use 1M for the most recent daily history.",
        ["invalid-basis"] = "Unknown basis. Use TotalReturn or PriceOnly.",
        ["invalid-currency"] = "Unknown currency. Use EUR or USD, or leave it out for the quoted currency.",
        ["invalid-type"] = "Unknown type. Use stock, etp, crypto, index, commodity, cash or other.",
        ["invalid-page"] = "The page must be 1 or more.",
        ["invalid-simulation"] = "Check the simulation: amounts of 0 or more (not both 0), and 1 to 30 years.",
        ["no-history"] = "This asset has no price history stored yet. Try again in a moment, or use get_instrument to see which sources failed.",
        ["analysis-not-found"] = "There is no such version. Use get_saved_analysis to see the versions that exist.",
        ["analysis-invalid-sections"] = "sections must be an object with the section names as keys.",
        ["analysis-invalid-language"] = "language must be a code such as es or en.",
        ["analysis-unknown-field"] = "The analysis has a section that does not exist. Use only summary, performanceAndRisk, income, whatToWatch, openQuestions, businessModel, moat, growthRunway, capitalAllocation and risks (the last five may each have a mark in businessModelMark, moatMark, growthRunwayMark, capitalAllocationMark and risksMark).",
        ["analysis-verdict-field"] = "The analysis has a field that reads as a verdict or advice. There is no place for buy or sell, target prices or portfolio splits: describe and explain, the person decides.",
        ["analysis-section-missing"] = "A required section is missing or empty. summary, performanceAndRisk and whatToWatch are required.",
        ["analysis-section-invalid"] = "A section must be a single text.",
        ["analysis-section-too-long"] = "A section is longer than its limit (summary 800, performanceAndRisk 1500, income 600, whatToWatch 1200, openQuestions 800, businessModel 800, moat 800, growthRunway 800, capitalAllocation 800, risks 1200 characters). Shorten it.",
        ["analysis-mark-invalid"] = "A mark must be evidence (the sources show signs of it), concern (the sources show a concern) or unclear (the sources do not settle it).",
        ["analysis-mark-without-text"] = "A mark only goes with the text section it marks (moatMark with moat, and so on). Add the text, or leave the mark out.",
        ["analysis-too-large"] = "The analysis is too large. Shorten the sections.",
        ["analysis-save-conflict"] = "Another save happened at the same moment. Check get_saved_analysis and, if yours is not there, save again.",

        // The weekly funnel (INV-6)
        ["invalid-scope"] = "Unknown scope. Use global, region:US, region:Europe, sector:<key>, industry:<key>, region:<R>,sector:<key> or index:<key> (keys as in get_funnel_status).",
        ["no-funnel-run"] = "The weekly screen has not run yet, so there is nothing to show. Try again after the next Monday run.",
        ["run-not-found"] = "There is no such run. Leave the run out for the latest one.",
        ["region-not-ranked"] = "The weekly screen does not rank this stock's region yet, so it has no rank or valuation range. Use get_fundamentals for its accounts.",
        ["not-evaluated"] = "The latest run did not evaluate this asset (it is not a stock in a ranked region). Use get_fundamentals for its accounts.",

        // The warning checks (INV-7)
        ["checks-not-available"] = "The warning checks exist for stocks only. For anything else use get_instrument.",

        // Trees
        ["invalid-name"] = "Check the name: up to 200 characters and no \"/\".",
        ["invalid-node"] = "Give a path (like Housekeeping/Taxes) and, for a new top-level category, optionally its kind.",
        ["invalid-style"] = "Check the colour (like #1a2b3c); a tag has no nature.",
        ["duplicate-name"] = "A sibling already has that name.",
        ["node-protected"] = "That category is built in (internal transfers, savings, refunds, uncategorised): it can be renamed but not moved or archived.",
        ["node-archived"] = "That node is archived. Restore it first with update_category or update_tag (archive: false).",
        ["parent-archived"] = "The parent is archived. Restore it first.",
        ["category-archived"] = "That category is archived. Restore it first with update_category (archive: false).",
        ["tag-archived"] = "That tag is archived. Restore it first with update_tag (archive: false).",
        ["cycle"] = "A node cannot be moved under itself or its own descendants.",
        ["max-depth"] = "That would nest too deeply (at most 8 levels).",
        ["tree-too-large"] = "There are too many nodes in this tree.",
        ["kind-change-has-movements"] = "Moving it there would change the kind of a category that already holds movements (a transfer, saving or refund category). Reclassify the movements first.",
        ["same-node"] = "Choose a different destination.",

        // Change sets
        ["change-set-expired"] = "The draft expired after 15 minutes. Propose it again.",
        ["change-set-too-large"] = "That would change too many movements for one change set (the limit is 2,000). Narrow the filter, for example by date range or account, and do it in steps.",
        ["change-set-not-applicable"] = "This change set cannot be applied (it was undone, or was applied by someone else a moment ago). Check list_change_sets.",
        ["change-set-not-applied"] = "That change set was not applied, so there is nothing to undo.",
        ["change-set-not-undoable"] = "That change set cannot be undone as a whole.",
        ["changed-since-draft"] = "A movement changed while this was being applied. Nothing was changed: propose it again.",
        ["changed-since-apply"] = "Some movements changed after the change set was applied, so they were left as they are.",

        // Dashboard cards
        ["invalid-card"] = "Check the card: a title of 1 to 60 characters and 1 to 12 rows, each with a label (up to 40 characters) and a categoryPath or tagPath, and sign net, debit or credit.",
        ["card-not-found"] = "That card does not exist. Use list_dashboard_cards to see the ids.",
        ["card-limit"] = "A family can have up to 20 cards. Delete one first, with the person's agreement.",

        // MCP's own
        ["not-for-mcp"] = "That change set is too large for a connection to apply or undo (the limit is 2,000 movements). Do it in the app, or propose a smaller one.",
        ["write-access-needed"] = "This connection was not granted write access. Disconnect and connect again, leaving \"Change how it is classified\" ticked.",
        ["market-access-needed"] = "This connection was not granted market access. Disconnect and connect again, leaving \"Read market information\" ticked.",
        ["investment-write-needed"] = "This connection cannot save analyses. Disconnect and connect again, leaving both \"Read market information\" and \"Save investment analyses for your family\" ticked.",
        ["unknown-prompt"] = "There is no such prompt for this connection.",
        ["unknown-tool"] = "There is no such tool.",
        ["tool-unavailable"] = "That tool is not available to this connection.",
        ["both-or-neither"] = "Give exactly one of the alternatives named in the tool description.",
    };

    public static string Describe(string? code) =>
        code is not null && Messages.TryGetValue(code, out var message) ? message : $"The request was refused ({code ?? "unknown"}).";

    public static McpRefusalException Refuse(string code) => new(Describe(code));

    /// <summary>A refusal that is the model's own mistake with a path or argument: fixed text plus the name it used, so it can correct itself.</summary>
    public static McpRefusalException Refuse(string code, string detail) => new($"{Describe(code)} ({detail})");

    public static T Unwrap<T>(this Result<T> result) => result.IsSuccess ? result.Value! : throw Refuse(result.Code!);

    public static void Unwrap(this Result result)
    {
        if (!result.IsSuccess)
        {
            throw Refuse(result.Code!);
        }
    }
}
