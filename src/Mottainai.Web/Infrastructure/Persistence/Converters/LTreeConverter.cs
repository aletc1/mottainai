using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Mottainai.Web.Infrastructure.Persistence.Converters;

/// <summary>The domain keeps a node's path as a string (<c>LTree</c> belongs to the Npgsql provider and the domain must not depend on it); the column is <c>ltree</c>.</summary>
public sealed class LTreeConverter() : ValueConverter<string, LTree>(path => new LTree(path), path => path.ToString());
