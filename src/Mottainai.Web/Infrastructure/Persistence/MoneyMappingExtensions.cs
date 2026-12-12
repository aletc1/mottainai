using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Infrastructure.Persistence;

public static class MoneyMappingExtensions
{
    /// <summary>Maps <see cref="Money"/> to the columns <c>amount numeric(18,2)</c> and <c>currency char(3)</c>.</summary>
    public static void ConfigureMoney<TEntity>(this EntityTypeBuilder<TEntity> builder, Expression<Func<TEntity, Money>> property)
        where TEntity : class
    {
        builder.ComplexProperty(property, money =>
        {
            money.Property(m => m.Amount).HasColumnName("amount").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("currency").HasMaxLength(3).IsFixedLength();
        });
    }
}
