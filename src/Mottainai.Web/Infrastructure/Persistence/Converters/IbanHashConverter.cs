using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Infrastructure.Persistence.Converters;

public sealed class IbanHashConverter() : ValueConverter<IbanHash, byte[]>(h => h.ToArray(), b => new IbanHash(b));
