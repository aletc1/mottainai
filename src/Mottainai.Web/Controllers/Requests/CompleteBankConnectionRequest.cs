namespace Mottainai.Web.Controllers.Requests;

/// <summary>The code and the state of a bank redirect that reached a browser with no session (a bank app's in-app browser): the SPA sends them once the person signs in.</summary>
public sealed record CompleteBankConnectionRequest(string? Code, string? State)
{
    public override string ToString() => nameof(CompleteBankConnectionRequest);
}
