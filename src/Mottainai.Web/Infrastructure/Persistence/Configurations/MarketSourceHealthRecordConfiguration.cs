using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketSourceHealthRecordConfiguration : IEntityTypeConfiguration<MarketSourceHealthRecord>
{
    public void Configure(EntityTypeBuilder<MarketSourceHealthRecord> builder)
    {
        builder.ToTable("market_source_health");
        builder.HasKey(x => x.Source);
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.Property(x => x.LastErrorCode).HasMaxLength(100);
    }
}
