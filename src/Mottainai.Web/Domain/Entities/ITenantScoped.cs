namespace Mottainai.Web.Domain.Entities;

/// <summary>An entity that belongs to one tenant. It gets a global query filter, the SaveChanges guard and composite foreign keys.</summary>
public interface ITenantScoped
{
    Guid TenantId { get; set; }
}
