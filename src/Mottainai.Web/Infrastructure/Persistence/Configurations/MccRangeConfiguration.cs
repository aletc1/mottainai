using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MccRangeConfiguration : IEntityTypeConfiguration<MccRange>
{
    public void Configure(EntityTypeBuilder<MccRange> builder)
    {
        builder.ToTable("mcc_map", table => table.HasCheckConstraint("ck_mcc_map_range", "mcc_from <= mcc_to"));
        builder.HasKey(r => new { r.MccFrom, r.MccTo });
        builder.Property(r => r.MccFrom).ValueGeneratedNever();
        builder.Property(r => r.MccTo).ValueGeneratedNever();
        builder.Property(r => r.CategoryKey).HasMaxLength(100);
    }
}
