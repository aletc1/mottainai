using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class OfficialSourceStateConfiguration : IEntityTypeConfiguration<OfficialSourceState>
{
    public void Configure(EntityTypeBuilder<OfficialSourceState> builder)
    {
        builder.ToTable("official_source_state");
        builder.HasKey(x => x.Source);
        builder.Property(x => x.Source).HasMaxLength(20).ValueGeneratedNever();
    }
}
