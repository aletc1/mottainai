using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class SyncWindowConfiguration : IEntityTypeConfiguration<SyncWindow>
{
    public void Configure(EntityTypeBuilder<SyncWindow> builder)
    {
        builder.ToTable("sync_windows");
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.HasIndex(w => w.WindowAt).IsUnique();
    }
}
