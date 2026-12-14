using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market;

public sealed class LookupInstrumentHandler(IAppDbContext db, ISymbolResolver figi, IMarketSettings settings, TimeProvider clock)
    : IRequestHandler<LookupInstrument, ValueTask<Result<InstrumentSummaryDto>>>
{
    private const int MaxNameLength = 200;

    public async ValueTask<Result<InstrumentSummaryDto>> Handle(LookupInstrument request, CancellationToken cancellationToken)
    {
        var isin = request.Isin?.Trim().ToUpperInvariant();
        if (!Isin.IsValid(isin))
        {
            return Result.Fail<InstrumentSummaryDto>(ErrorKind.Invalid, "invalid-isin");
        }

        var known = await db.MarketInstruments.FirstOrDefaultAsync(i => i.Key == isin, cancellationToken);
        if (known is not null)
        {
            // A catalogue that dropped it deactivated it: asking for it again brings it back, as a weekly refresh that lists it would.
            if (!known.IsActive)
            {
                known.IsActive = true;
                await db.SaveChangesAsync(cancellationToken);
            }

            return Result.Ok(InstrumentMapper.Summary(known));
        }

        // The daily cap counts what was stored; every attempt, found or not, is bounded by the endpoint's per-minute window (RateLimits:MarketLookupsPerMinute). Two requests racing past the cap
        // can overshoot it by at most that window: it protects the shared catalogue from growth, it is not an exact quota.
        var now = clock.GetUtcNow();
        var since = now.AddDays(-1);
        if (settings.IsinLookupsPerDay <= 0 || await db.BrokerCatalog.CountAsync(b => b.Source == Isin.SourceName && b.FetchedAt > since, cancellationToken) >= settings.IsinLookupsPerDay)
        {
            return Result.Fail<InstrumentSummaryDto>(ErrorKind.Unavailable, "lookup-limit-reached");
        }

        IReadOnlyList<FigiListing> listings;
        try
        {
            var resolved = await figi.ResolveIsinsAsync([isin!], cancellationToken);
            listings = resolved.Count > 0 ? resolved[0] : [];
        }
        catch (MarketSourceException ex)
        {
            return Result.Fail<InstrumentSummaryDto>(ErrorKind.Unavailable, ex.Code);
        }

        var listing = listings.FirstOrDefault(l => l.SecurityType is not null && !string.IsNullOrWhiteSpace(l.Name));
        if (listing is null)
        {
            return Result.Fail<InstrumentSummaryDto>(ErrorKind.NotFound, "isin-not-found");
        }

        // Only what the explorer can show with a price and a history: a stock or an ETP. Anything else (a bond, a warrant, a fund unit) is refused, not stored as "other".
        var classification = AssetClassifier.Classify(new CatalogueFacts(listing.SecurityType!, isin, null, null));
        if (classification.AssetClass is not (AssetClass.Stock or AssetClass.Etp))
        {
            return Result.Fail<InstrumentSummaryDto>(ErrorKind.Invalid, "isin-not-supported");
        }

        var name = listing.Name!.Trim();
        name = name.Length > MaxNameLength ? name[..MaxNameLength] : name;
        var country = CountryNames.FromIsin(isin);
        var instrument = new MarketInstrument
        {
            Key = isin!,
            Isin = isin,
            Name = name,
            AssetClass = classification.AssetClass,
            AssetClassOrigin = classification.Origin,
            EtpKind = classification.EtpKind,
            Subtitle = classification.AssetClass == AssetClass.Stock ? country : null,
            Country = country is null ? null : isin![..2],
            SecurityType = listing.SecurityType,
            HomeMic = classification.AssetClass == AssetClass.Stock ? HomeMarkets.MicFromIsin(isin) : null,
            SearchText = SearchText.Normalise(name, isin),
            IsActive = true,
        };
        if (instrument.HomeMic is not null)
        {
            // Only the ISIN's country is known here; the nightly job refines it from what OpenFIGI lists.
            (instrument.HomeMicOrigin, instrument.Region) = (HomeMicOrigin.IsinPrefix, HomeMarkets.RegionOf(instrument.HomeMic, settings.HomeMarketTable()));
        }

        db.MarketInstruments.Add(instrument);
        db.BrokerCatalog.Add(new BrokerCatalogEntry { Source = Isin.SourceName, InstrumentId = instrument.Id, RawType = listing.SecurityType!, Country = instrument.Country, FetchedAt = now, LastSeenAt = now });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Somebody added it between our check and our save (the unique key): theirs stands.
            var theirs = await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == isin, CancellationToken.None);
            if (theirs is null)
            {
                throw;
            }

            return Result.Ok(InstrumentMapper.Summary(theirs));
        }

        return Result.Ok(InstrumentMapper.Summary(instrument));
    }
}
