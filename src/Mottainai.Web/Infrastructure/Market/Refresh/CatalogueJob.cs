using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The weekly catalogue refresh: the source's instruments are upserted (class derived by <see cref="AssetClassifier"/> unless a person set it), their raw rows kept, and instruments the source
/// stopped listing are deactivated, never deleted. Idempotent: a second run changes nothing. Symbols are not resolved here (thousands of ISINs against a paced source): the warm-up does it for
/// the most popular ones and the asset page does it on first view.
/// </summary>
public sealed class CatalogueJob(IServiceScopeFactory scopes, IBrokerCatalogSource source, TimeProvider clock, IOptions<MarketOptions> options) : IMarketRefreshJob
{
    private const string YahooProvider = "yahoo";

    public MarketRunKind Kind => MarketRunKind.Catalogue;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        var entries = await source.FetchAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var homeMarkets = options.Value.HomeMarketTable();
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

        var instruments = await db.MarketInstruments.ToDictionaryAsync(i => i.Key, cancellationToken);
        // A source whose format changed answers with (almost) nothing: deactivating everything it no longer lists would empty the explorer on a "successful" run.
        var activeBefore = instruments.Values.Count(i => i.IsActive);
        if (entries.Count == 0 || (activeBefore >= 20 && entries.Count < activeBefore / 2))
        {
            throw new MarketSourceException(source.Name, "schema-changed");
        }

        var catalogue = await db.BrokerCatalog.Where(b => b.Source == source.Name).ToDictionaryAsync(b => b.InstrumentId, cancellationToken);
        var symbols = await db.InstrumentSymbols.Where(s => s.Provider == YahooProvider).ToDictionaryAsync(s => s.InstrumentId, cancellationToken);
        var descriptions = await db.AssetDescriptions.Where(d => d.Licence == "Propio").ToDictionaryAsync(d => d.InstrumentId, cancellationToken);
        var seen = new HashSet<Guid>();
        var processed = 0;

        foreach (var entry in entries)
        {
            var classification = AssetClassifier.Classify(new CatalogueFacts(entry.RawType, entry.Isin, null, entry.SeedClass));
            if (!instruments.TryGetValue(entry.Key, out var instrument))
            {
                instrument = new MarketInstrument { Key = entry.Key, Name = entry.Name, AssetClass = classification.AssetClass, AssetClassOrigin = classification.Origin, SearchText = string.Empty };
                db.MarketInstruments.Add(instrument);
                instruments[entry.Key] = instrument;
            }

            Apply(instrument, entry, classification, homeMarkets);
            seen.Add(instrument.Id);

            if (entry.YahooSymbol is { } symbol && (!symbols.TryGetValue(instrument.Id, out var stored) || stored.Origin == SymbolOrigin.Seed))
            {
                if (stored is null)
                {
                    stored = new InstrumentSymbol { InstrumentId = instrument.Id, Provider = YahooProvider, Symbol = symbol, Origin = SymbolOrigin.Seed };
                    db.InstrumentSymbols.Add(stored);
                    symbols[instrument.Id] = stored;
                }

                stored.Symbol = symbol;
                instrument.Venue ??= entry.Venue ?? YahooSymbolMapper.VenueOf(symbol);
            }

            // The curated text of a seed instrument (the cash account has no Wikipedia page): kept as our own, never mixed with a Wikipedia summary.
            if (entry.Description is { } text)
            {
                if (!descriptions.TryGetValue(instrument.Id, out var description))
                {
                    description = new MarketAssetDescription { InstrumentId = instrument.Id, Language = "es", Title = entry.Name, Text = text, SourceUrl = string.Empty, Licence = "Propio", FetchedAt = now };
                    db.AssetDescriptions.Add(description);
                    descriptions[instrument.Id] = description;
                }

                (description.Title, description.Text) = (entry.Name, text);
            }

            if (!catalogue.TryGetValue(instrument.Id, out var row))
            {
                row = new BrokerCatalogEntry { Source = source.Name, InstrumentId = instrument.Id, RawType = entry.RawType, FetchedAt = now, LastSeenAt = now };
                db.BrokerCatalog.Add(row);
                catalogue[instrument.Id] = row;
            }

            (row.RawType, row.Country, row.Derivatives, row.Indices, row.PopularityRank, row.FetchedAt, row.LastSeenAt) = (entry.RawType, entry.Country, entry.Derivatives, entry.Indices, entry.PopularityRank, now, now);

            if (++processed % 1000 == 0)
            {
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        // Listed before, not listed now: deactivated (and the explorer stops showing it), never deleted.
        var vanished = 0;
        var byId = instruments.Values.ToDictionary(i => i.Id);
        foreach (var instrumentId in catalogue.Keys.Where(id => !seen.Contains(id)))
        {
            var gone = byId[instrumentId];
            if (gone.IsActive)
            {
                gone.IsActive = false;
                vanished++;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        return new JobResult(entries.Count, entries.Count, 0, vanished);
    }

    private static void Apply(MarketInstrument instrument, CatalogueEntry entry, AssetClassification classification, IReadOnlyDictionary<string, HomeMarket> homeMarkets)
    {
        // A class a person set in /admin is never overwritten by an import.
        if (instrument.AssetClassOrigin != ClassOrigin.Manual)
        {
            instrument.AssetClass = classification.AssetClass;
            instrument.AssetClassOrigin = classification.Origin;
            instrument.EtpKind = classification.EtpKind;
        }

        ApplyHomeMarket(instrument, entry, classification, homeMarkets);
        instrument.Isin = entry.Isin;
        instrument.Name = entry.Name;
        instrument.DisplayTicker ??= entry.DisplayTicker;
        instrument.Subtitle = entry.Subtitle ?? instrument.Subtitle;
        instrument.Country ??= entry.Country;
        instrument.Currency ??= entry.Currency;
        instrument.Venue ??= entry.Venue;
        instrument.Derivatives = entry.Derivatives;
        instrument.PopularityRank = entry.PopularityRank;
        instrument.SearchText = SearchText.Normalise([entry.Name, instrument.DisplayTicker, entry.Isin, entry.Key, .. entry.Aliases]);
        instrument.IsActive = true;
    }

    /// <summary>
    /// The home market: Frankfurt's statement wins over a guess, a person's correction wins over both (and is kept), and the region is derived again every run so a change of the table
    /// takes effect without touching the rows by hand.
    /// </summary>
    private static void ApplyHomeMarket(MarketInstrument instrument, CatalogueEntry entry, AssetClassification classification, IReadOnlyDictionary<string, HomeMarket> homeMarkets)
    {
        if (instrument.HomeMicOrigin != HomeMicOrigin.Manual)
        {
            if (entry.HomeMic is { } mic)
            {
                (instrument.HomeMic, instrument.HomeMicOrigin) = (mic, HomeMicOrigin.Frankfurt);
            }
            else if (classification.AssetClass == AssetClass.Stock && instrument.HomeMic is null && HomeMarkets.MicFromIsin(entry.Isin) is { } guess)
            {
                (instrument.HomeMic, instrument.HomeMicOrigin) = (guess, HomeMicOrigin.IsinPrefix);
            }
        }

        instrument.Region = HomeMarkets.RegionOf(instrument.HomeMic, homeMarkets);
    }
}
