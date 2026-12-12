using Mottainai.Web.Application.Tenancy;

namespace Mottainai.Web.Infrastructure.Tenancy;

/// <summary>
/// The tenant scope of the current async flow. A singleton: the scope lives in an <see cref="AsyncLocal{T}"/>, so concurrent requests
/// and jobs each see their own, and a scope ends when its <see cref="IDisposable"/> is disposed.
/// </summary>
public sealed partial class AmbientTenantContext(ILogger<AmbientTenantContext> logger) : ITenantContext, ITenantScopeFactory
{
    private static readonly AsyncLocal<Scope?> Current = new();

    public bool IsSystem => Current.Value?.IsSystem == true;

    public Guid? TenantId => Current.Value?.TenantId;

    public IDisposable BeginTenantScope(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("A tenant scope needs a tenant id.", nameof(tenantId));
        }

        return Push(new Scope(tenantId, IsSystem: false));
    }

    public IDisposable BeginSystemScope(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        LogSystemScope(reason);

        return Push(new Scope(null, IsSystem: true));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "System tenant scope opened: {Reason}")]
    private partial void LogSystemScope(string reason);

    private static Restore Push(Scope scope)
    {
        var previous = Current.Value;
        Current.Value = scope;

        return new Restore(previous);
    }

    private sealed record Scope(Guid? TenantId, bool IsSystem);

    private sealed class Restore(Scope? previous) : IDisposable
    {
        public void Dispose() => Current.Value = previous;
    }
}
