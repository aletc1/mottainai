namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>Where to send the person to authenticate at the bank. The address is one-time and is never logged.</summary>
public sealed record StartedConnectionDto(string RedirectUrl)
{
    public override string ToString() => nameof(StartedConnectionDto);
}
