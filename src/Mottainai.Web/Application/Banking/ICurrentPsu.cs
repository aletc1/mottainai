namespace Mottainai.Web.Application.Banking;

/// <summary>
/// The end user's own request as <c>Psu-*</c> headers, or null when nobody is present (background work). It holds an IP address, so it is only ever passed on to the bank
/// call it was meant for and is never stored or logged.
/// </summary>
public interface ICurrentPsu
{
    PsuContext? Current { get; }
}
