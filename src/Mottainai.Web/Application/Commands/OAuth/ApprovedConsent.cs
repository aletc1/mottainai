namespace Mottainai.Web.Application.Commands.OAuth;

/// <summary>The ticket goes into a cookie set by the controller; only the redirect is sent to the SPA.</summary>
public sealed record ApprovedConsent(string Ticket, string Redirect);
