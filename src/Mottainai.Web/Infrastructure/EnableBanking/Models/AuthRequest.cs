namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>Body of <c>POST /auth</c>.</summary>
public sealed record AuthRequest(AuthAccess Access, AuthAspsp Aspsp, string State, string RedirectUrl, string PsuType, string? Language = null);
