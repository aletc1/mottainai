namespace Mottainai.Web.Application.Tenancy;

/// <summary>A save tried to create, change or delete an entity of another tenant (or an entity without one).</summary>
public sealed class TenantViolationException(string message) : InvalidOperationException(message);
