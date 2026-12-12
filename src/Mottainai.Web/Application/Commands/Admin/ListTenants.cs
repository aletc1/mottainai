using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;

namespace Mottainai.Web.Application.Commands.Admin;

public sealed record ListTenants : IRequest<ListTenants, ValueTask<IReadOnlyList<TenantSummary>>>;
