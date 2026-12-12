using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>A user of the family. <c>UserId</c> refers to ASP.NET Identity and is unique: one user belongs to one family.</summary>
public sealed class TenantMember : ITenantScoped
{
    public Guid TenantId { get; set; }

    public Guid UserId { get; init; }

    public MemberRole Role { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
