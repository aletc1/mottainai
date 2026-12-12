namespace Mottainai.Web.Application.Tenancy;

/// <summary>Tenant data was touched with neither a tenant scope nor the system scope. An empty result would hide the bug, so it throws.</summary>
public sealed class TenantContextMissingException()
    : InvalidOperationException("Tenant data was accessed without a tenant scope or a system scope.");
