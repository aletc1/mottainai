namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>Body of <c>GET /sessions/{id}</c>. <c>Status</c> is AUTHORIZED, EXPIRED, REVOKED, CLOSED, INVALID, ...</summary>
public sealed record SessionStatusResponse(string Status);
