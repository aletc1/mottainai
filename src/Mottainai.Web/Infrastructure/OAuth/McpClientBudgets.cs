namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// Per-process ceilings on the two ways a client row can appear. They are separate on purpose: dynamic registration is open to anyone (20 an hour per address
/// at the edge, but many addresses), so if it drew from the same pool it could use it up and lock Claude's own metadata document out.
/// </summary>
public sealed class McpClientBudgets(TimeProvider clock)
{
    /// <summary>Downloads of metadata documents (metadata-document clients only).</summary>
    public FixedWindowBudget Fetches { get; } = new(30, TimeSpan.FromMinutes(1), clock);

    /// <summary>New clients created from a document that was fetched AND validated.</summary>
    public FixedWindowBudget NewDocumentClients { get; } = new(30, TimeSpan.FromHours(1), clock);

    /// <summary>New clients created by dynamic registration.</summary>
    public FixedWindowBudget NewRegisteredClients { get; } = new(30, TimeSpan.FromHours(1), clock);
}
