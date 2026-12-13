using DispatchR;
using Mottainai.Web.Application.Commands.ChangeSets;

namespace Mottainai.Web.Mcp;

/// <summary>A draft change set as the write tools return it: the diff in paths, a sample of the rows with their bank text marked untrusted, and what to do next.</summary>
public static class McpDrafts
{
    private const int SampleSize = 20;

    public static async Task<object> ShapeAsync(IMediator mediator, McpTreePaths paths, ChangeSetDto draft, CancellationToken cancellationToken)
    {
        var rows = (await mediator.Send(new GetChangeSetItems(draft.Id, 1, SampleSize, null), cancellationToken)).Unwrap();
        var all = await paths.PathsAsync(cancellationToken);
        return new
        {
            changeSet = await McpMapper.ChangeSetAsync(draft, paths, cancellationToken),
            sample = rows.Items.Select(i => McpMapper.ChangeSetItem(i, all)),
            sampleOf = rows.Total,
            next = "Nothing has changed yet. Show the person this diff; only if they agree call apply_change_set with this id before it expires.",
            note = McpNotes.BankText,
        };
    }
}
