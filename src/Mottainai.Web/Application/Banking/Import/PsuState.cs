namespace Mottainai.Web.Application.Banking.Import;

/// <summary>
/// The PSU headers a run still sends. A bank wants all of them or none, so when one rejects them the run stops sending them for every later call, on every account. Shared by the
/// accounts of one run on purpose.
/// </summary>
public sealed class PsuState(PsuContext? initial)
{
    public PsuContext? Current { get; set; } = initial;
}
