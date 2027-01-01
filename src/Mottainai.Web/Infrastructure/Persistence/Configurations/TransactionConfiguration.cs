using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("transactions");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.HasAlternateKey(t => new { t.TenantId, t.Id });

        builder.Property(t => t.EntryReference).HasMaxLength(200);
        builder.Property(t => t.ContentHash).HasMaxLength(64).IsFixedLength();
        builder.ConfigureMoney(t => t.Amount);
        builder.Property(t => t.CounterpartyName).HasMaxLength(500);
        builder.Property(t => t.Description).HasMaxLength(2000);
        builder.Property(t => t.Mcc).HasMaxLength(4).IsFixedLength();
        builder.Property(t => t.BankTxCode).HasMaxLength(200);
        builder.Property(t => t.BankTxSubCode).HasMaxLength(200);
        builder.Property(t => t.Raw).HasColumnType("jsonb");

        // Dashboard and multi-year evolution queries.
        builder.HasIndex(t => new { t.TenantId, t.BookingDate });
        builder.HasIndex(t => new { t.TenantId, t.CategoryId, t.BookingDate });
        builder.HasIndex(t => new { t.TenantId, t.BankAccountId, t.BookingDate });

        // Deduplication (docs/decisions/0001-transaction-deduplication.md).
        builder.HasIndex(t => new { t.BankAccountId, t.EntryReference }).IsUnique().HasFilter("entry_reference IS NOT NULL");
        builder.HasIndex(t => new { t.BankAccountId, t.ContentHash, t.Occurrence }).IsUnique().HasFilter("entry_reference IS NULL AND status = 'Booked'");

        builder.HasOne<BankAccount>().WithMany().HasForeignKey(t => new { t.TenantId, t.BankAccountId }).HasPrincipalKey(a => new { a.TenantId, a.Id });

        // Optional composite keys, without navigation properties: EF then never tries to null tenant_id when it clears the optional half.
        builder.HasOne<Category>().WithMany().HasForeignKey(t => new { t.TenantId, t.CategoryId }).HasPrincipalKey(c => new { c.TenantId, c.Id }).IsRequired(false);
        builder.Property(t => t.ManualLocked).HasDefaultValue(false);
        builder.HasOne<ClassificationRule>().WithMany().HasForeignKey(t => new { t.TenantId, t.RuleId }).HasPrincipalKey(r => new { r.TenantId, r.Id }).IsRequired(false);
        builder.HasOne<ChangeSet>().WithMany().HasForeignKey(t => new { t.TenantId, t.ChangeSetId }).HasPrincipalKey(c => new { c.TenantId, c.Id }).IsRequired(false);
        builder.HasOne<Transaction>().WithMany().HasForeignKey(t => new { t.TenantId, t.TransferPairId }).HasPrincipalKey(t => new { t.TenantId, t.Id }).IsRequired(false);
        builder.HasOne<Transaction>().WithMany().HasForeignKey(t => new { t.TenantId, t.SupersededById }).HasPrincipalKey(t => new { t.TenantId, t.Id }).IsRequired(false);

        builder.HasOne<BankAccount>().WithMany().HasForeignKey(t => new { t.TenantId, t.CardAccountId }).HasPrincipalKey(a => new { a.TenantId, a.Id }).IsRequired(false);
        builder.HasIndex(t => new { t.TenantId, t.CardAccountId }).HasFilter("card_account_id IS NOT NULL");

        // The review list and the attention count: only the few rows the bank stopped returning.
        builder.HasIndex(t => new { t.TenantId, t.MissingFromSourceAt }).HasFilter("missing_from_source_at IS NOT NULL");
    }
}
