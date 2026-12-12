using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Mottainai.Web.Application.Tenancy;

namespace Mottainai.Web.Infrastructure.Persistence;

/// <summary>Used only by <c>dotnet ef migrations add</c>, which never opens a connection: the connection string is a placeholder.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MottainaiDbContext>
{
    public MottainaiDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MottainaiDbContext>()
            .UseNpgsql("Host=localhost;Database=design-time-only")
            .UseSnakeCaseNamingConvention()
            .Options;

        return new MottainaiDbContext(options, new NoTenantContext(), TimeProvider.System);
    }

    private sealed class NoTenantContext : ITenantContext
    {
        public bool IsSystem => false;

        public Guid? TenantId => null;
    }
}
