using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Tenants;

/// <summary>Creates a family and copies the category template into it. Members and the owner are added by S4.</summary>
public sealed record CreateTenant(string Name) : IRequest<CreateTenant, ValueTask<Guid>>;
