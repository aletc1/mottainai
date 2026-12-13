using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class IndexMembershipConfiguration : IEntityTypeConfiguration<IndexMembership>
{
    public void Configure(EntityTypeBuilder<IndexMembership> builder)
    {
        builder.ToTable("index_memberships");
        builder.HasKey(x => new { x.InstrumentId, x.IndexKey });
        builder.Property(x => x.IndexKey).HasMaxLength(40);
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}
