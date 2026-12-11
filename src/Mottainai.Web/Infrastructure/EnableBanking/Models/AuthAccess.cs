namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>Requested consent. <c>ValidUntil</c> must not exceed now plus the bank's <c>maximum_consent_validity</c>.</summary>
public sealed record AuthAccess(DateTimeOffset ValidUntil);
