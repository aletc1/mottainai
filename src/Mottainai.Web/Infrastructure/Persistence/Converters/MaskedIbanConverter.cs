using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Infrastructure.Persistence.Converters;

public sealed class MaskedIbanConverter() : ValueConverter<MaskedIban, string>(i => i.Value, s => MaskedIban.Parse(s));
