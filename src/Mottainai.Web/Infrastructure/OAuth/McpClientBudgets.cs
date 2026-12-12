namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>Per-process ceilings shared by the two ways a client row can appear (metadata document and dynamic registration), so neither can be used to fill the table or to make the server fetch URLs for a stranger.</summary>
public sealed class McpClientBudgets(TimeProvider clock)
{
    public FixedWindowBudget Fetches { get; } = new(30, TimeSpan.FromMinutes(1), clock);

    public FixedWindowBudget NewClients { get; } = new(30, TimeSpan.FromHours(1), clock);
}
