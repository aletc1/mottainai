using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>
/// Signs the <c>state</c> sent to the bank (app + bank + a nonce) so the callback can trust it, expires it and accepts it
/// once. Used nonces are kept in memory: a restart forgets them, but the 15 minute lifetime bounds the exposure.
/// </summary>
public sealed class SpikeStateProtector(IDataProtectionProvider provider)
{
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromMinutes(15);

    private readonly ITimeLimitedDataProtector _protector =
        provider.CreateProtector("Mottainai.Spike.EnableBanking.State").ToTimeLimitedDataProtector();

    private readonly ConcurrentDictionary<string, byte> _usedNonces = new();

    public string Protect(string app, string aspsp, string country, TimeSpan? lifetime = null)
    {
        var state = new SpikeState(app, aspsp, country, Guid.NewGuid().ToString("N"));

        return _protector.Protect(JsonSerializer.Serialize(state), lifetime ?? DefaultLifetime);
    }

    /// <summary>Returns the state if it is authentic, unexpired and not seen before; consuming it.</summary>
    public SpikeState? TryConsume(string? protectedState)
    {
        if (string.IsNullOrEmpty(protectedState))
        {
            return null;
        }

        try
        {
            var state = JsonSerializer.Deserialize<SpikeState>(_protector.Unprotect(protectedState));

            return state is not null && _usedNonces.TryAdd(state.Nonce, 0) ? state : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;
        }
    }
}
