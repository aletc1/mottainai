namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>Where to send the user (<c>Url</c>) to authenticate at the bank.</summary>
public sealed record AuthResponse(string Url, string AuthorizationId);
