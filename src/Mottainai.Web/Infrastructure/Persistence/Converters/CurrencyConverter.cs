using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Infrastructure.Persistence.Converters;

public sealed class CurrencyConverter() : ValueConverter<Currency, string>(c => c.Code, s => Currency.Of(s));
