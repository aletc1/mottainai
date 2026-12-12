using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Infrastructure.Identity;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class OAuthConsentTicketConfiguration : IEntityTypeConfiguration<OAuthConsentTicket>
{
    public void Configure(EntityTypeBuilder<OAuthConsentTicket> builder)
    {
        builder.ToTable("oauth_consent_tickets");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasMaxLength(64).ValueGeneratedNever();
        builder.Property(t => t.ClientId).HasMaxLength(2048);
        builder.Property(t => t.RedirectUri).HasMaxLength(2048);
        builder.Property(t => t.CodeChallenge).HasMaxLength(128);
        builder.Property(t => t.Scopes).HasMaxLength(200);
        builder.HasIndex(t => t.ExpiresAt);

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
