using System.ComponentModel;
using System.Text.Json;
using DispatchR;
using ModelContextProtocol.Server;
using Mottainai.Web.Application.Commands.Investment;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.Investment;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Mcp.Tools;

/// <summary>
/// Saving an analysis (INV-2, scope <c>investment.write</c>). A direct save, not a draft: it only adds a version and the family can delete it from the app (ADR 0018). It is annotated
/// destructive because saving the 21st version removes the oldest one, and it spends the write quota like every write.
/// </summary>
[McpServerToolType]
public sealed class AnalysisWriteTools(IMediator mediator, McpCaller caller, McpUrls urls)
{
    [McpServerTool(Name = "save_instrument_analysis", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [McpAccess(McpAccess.InvestmentWrite)]
    [Description("Saves your written analysis of an asset as a new version for the family, shown on the asset's page as \"Claude's analysis\". Call it only after the person has seen the analysis and agreed to save it. Sections (plain text, minimal markdown, no HTML): summary (what it is and what it is for, max 800 chars, required), performanceAndRisk (a plain reading of the figures the tools returned, with their dates, max 1500, required), income (dividends or why there are none, max 600), whatToWatch (risks and what to keep an eye on, max 1200, required), openQuestions (what the data does not answer, max 800). For a stock you may also answer, from its annual report, the questions of the long-term checklist that only reading can answer: businessModel (how it makes money, max 800), moat (lasting competitive advantages, max 800), growthRunway (opportunities to keep growing, max 800), capitalAllocation (how managers use capital: dividends, buybacks, acquisitions, new shares, max 800) and risks (what could harm the business, each with the report section that cites it, max 1200). Each of those five may carry a mark in its own section (businessModelMark, moatMark, growthRunwayMark, capitalAllocationMark, risksMark): evidence (the sources show signs of it), concern (the sources show a concern) or unclear (the sources do not settle it); a mark needs its text, and it describes what the sources show for that question, not the asset. Nothing else is accepted: no verdict, buy or sell, target price or portfolio split. The app records the data dates, the person and this client itself. At most 20 versions are kept per asset: saving one more removes the oldest.")]
    public async Task<object> SaveInstrumentAnalysis(
        [Description("The asset key from search_instruments.")] string key,
        [Description("The language the analysis is written in, such as es or en.")] string language,
        [Description("The sections object, for example {\"summary\":\"...\",\"performanceAndRisk\":\"...\",\"whatToWatch\":\"...\"}.")] JsonElement sections,
        CancellationToken cancellationToken = default)
    {
        // Checked here first only to tell the model exactly which field was wrong; the handler validates again and is the authority.
        if (!AnalysisSchema.IsValidLanguage(language))
        {
            throw McpRefusals.Refuse("analysis-invalid-language");
        }

        var check = AnalysisSchema.Validate(sections);
        if (!check.IsValid)
        {
            throw check.Detail is null ? McpRefusals.Refuse(check.Code!) : McpRefusals.Refuse(check.Code!, check.Detail);
        }

        var saved = (await mediator.Send(new SaveInstrumentAnalysis(key, language, sections, caller.ClientLabel, ChangeOrigin.Mcp), cancellationToken)).Unwrap();

        return new
        {
            saved = true,
            key,
            version = saved.Version,
            savedAt = saved.SavedAt,
            removedOldVersions = saved.Removed,
            appLink = McpMarketMapper.AppLink(urls, key),
            note = "Saved. The family sees it on the asset's page and can delete it there.",
        };
    }
}
