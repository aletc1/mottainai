using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;

namespace Mottainai.Web.Application.Commands.Admin;

public sealed class ListTenantsHandler(IPlatformAdminQueries queries) : IRequestHandler<ListTenants, ValueTask<IReadOnlyList<TenantSummary>>>
{
    public async ValueTask<IReadOnlyList<TenantSummary>> Handle(ListTenants request, CancellationToken cancellationToken) =>
        await queries.ListTenantsAsync(cancellationToken);
}
