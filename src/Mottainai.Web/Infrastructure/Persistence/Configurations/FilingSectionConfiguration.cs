using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class FilingSectionConfiguration : IEntityTypeConfiguration<FilingSection>
{
    public void Configure(EntityTypeBuilder<FilingSection> builder)
    {
        builder.ToTable("filing_sections");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Key).HasMaxLength(40);
        builder.Property(x => x.Heading).HasMaxLength(200);
        builder.Property(x => x.Text).HasColumnType("text");
        builder.HasOne<OfficialFiling>().WithMany().HasForeignKey(x => x.FilingId);
        builder.HasIndex(x => new { x.FilingId, x.Ordinal }).IsUnique().HasDatabaseName("ux_filing_sections_ordinal");
        builder.HasIndex(x => new { x.FilingId, x.Key });
    }
}
