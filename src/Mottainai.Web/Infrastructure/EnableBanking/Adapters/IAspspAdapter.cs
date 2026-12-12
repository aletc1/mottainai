using System.Text.Json;
using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Infrastructure.EnableBanking.Adapters;

/// <summary>
/// What is specific to one bank, kept out of the generic mapper. An adapter matches a bank by name and country, states what is known about its behaviour
/// (<see cref="Traits"/>) and may correct the mapped items using the raw JSON. The defaults describe a bank without quirks.
/// </summary>
public interface IAspspAdapter
{
    AspspTraits Traits => new();

    bool Matches(AspspRef aspsp);

    NormalizedTransaction Adjust(NormalizedTransaction transaction, JsonElement raw) => transaction;

    NormalizedAccount Adjust(NormalizedAccount account, JsonElement raw) => account;
}
