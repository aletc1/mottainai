using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class InstrumentAnalysisConfiguration : IEntityTypeConfiguration<InstrumentAnalysis>
{
    public void Configure(EntityTypeBuilder<InstrumentAnalysis> builder)
    {
        builder.ToTable("instrument_analyses");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Language).HasMaxLength(12);
        builder.Property(a => a.McpClient).HasMaxLength(200);
        builder.Property(a => a.Sections).HasColumnType("jsonb");
        builder.Property(a => a.Context).HasColumnType("jsonb");

        // Two saves racing for the same version: the loser hits this index and retries (docs/decisions/0018).
        builder.HasIndex(a => new { a.TenantId, a.InstrumentId, a.Version }).IsUnique();
        builder.HasIndex(a => new { a.TenantId, a.InstrumentId, a.CreatedAt });

        // A global instrument is referenced by id (ADR 0017), without cascading either way: removing data is always an explicit decision.
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(a => a.InstrumentId).IsRequired().OnDelete(DeleteBehavior.Restrict);
    }
}
