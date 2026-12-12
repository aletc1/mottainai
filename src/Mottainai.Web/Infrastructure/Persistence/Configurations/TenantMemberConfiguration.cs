using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Infrastructure.Identity;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class TenantMemberConfiguration : IEntityTypeConfiguration<TenantMember>
{
    public void Configure(EntityTypeBuilder<TenantMember> builder)
    {
        builder.ToTable("tenant_members");
        builder.HasKey(m => new { m.TenantId, m.UserId });
        builder.Property(m => m.UserId).ValueGeneratedNever();

        // One user, one family: S4 resolves the tenant from the user.
        builder.HasIndex(m => m.UserId).IsUnique();
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.UserId);
    }
}
