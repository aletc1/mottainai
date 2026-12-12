namespace Mottainai.Web.Domain.Entities;

/// <summary>Created and updated instants (UTC), stamped by the DbContext.</summary>
public interface ITimestamped
{
    DateTimeOffset CreatedAt { get; set; }

    DateTimeOffset UpdatedAt { get; set; }
}
