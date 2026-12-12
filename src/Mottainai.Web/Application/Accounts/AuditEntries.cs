using System.Text.Json;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Accounts;

/// <summary>Builds audit rows. Technical ids and codes only: never a token, an e-mail or a provider claim.</summary>
public static class AuditEntries
{
    public static AuditEntry Create(Guid? userId, string action, DateTimeOffset at, string? targetType = null, string? targetId = null, object? details = null) =>
        new()
        {
            UserId = userId,
            Action = action,
            TargetType = targetType,
            TargetId = targetId,
            At = at,
            Details = details is null ? null : JsonSerializer.Serialize(details),
        };
}
