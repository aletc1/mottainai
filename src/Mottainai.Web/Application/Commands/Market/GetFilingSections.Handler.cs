using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market;

public sealed class GetFilingSectionsHandler(IAppDbContext db) : IRequestHandler<GetFilingSections, ValueTask<Result<FilingSectionsDto>>>
{
    public async ValueTask<Result<FilingSectionsDto>> Handle(GetFilingSections request, CancellationToken cancellationToken)
    {
        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail<FilingSectionsDto>(ErrorKind.NotFound, "instrument-not-found");
        }

        if (instrument.AssetClass != AssetClass.Stock)
        {
            return Result.Fail<FilingSectionsDto>(ErrorKind.Invalid, "not-a-company");
        }

        if (request.Query is { } query && (query.Trim().Length < 3 || query.Length > FilingSearch.MaxQueryLength || FilingSearch.Terms(query).Count == 0))
        {
            return Result.Fail<FilingSectionsDto>(ErrorKind.Invalid, "invalid-query");
        }

        if (request.Part < 1)
        {
            return Result.Fail<FilingSectionsDto>(ErrorKind.Invalid, "invalid-part");
        }

        var company = instrument.OfficialCompanyId;
        var filing = company is null ? null : await db.OfficialFilings.AsNoTracking().Where(f => f.CompanyId == company).OrderByDescending(f => f.FiledOn).ThenByDescending(f => f.Accession).FirstOrDefaultAsync(cancellationToken);
        if (filing is null)
        {
            return Result.Fail<FilingSectionsDto>(ErrorKind.NotFound, "no-filing");
        }

        var source = await db.OfficialCompanies.AsNoTracking().Where(c => c.Id == company).Select(c => c.Source).FirstAsync(cancellationToken);
        var sections = await db.FilingSections.AsNoTracking().Where(s => s.FilingId == filing.Id).OrderBy(s => s.Ordinal).ToListAsync(cancellationToken);
        var reference = new FilingRefDto(source, filing.Form, filing.Accession, filing.FiledOn, filing.PeriodEnd, filing.DocumentUrl);
        var info = sections.Select(s => new FilingSectionInfoDto(s.Key, s.Heading, s.EstimatedTokens, FilingTextChunker.Chunk(s.Text).Count)).ToList();

        if (request.Section is { } wanted && sections.All(s => s.Key != wanted))
        {
            return Result.Fail<FilingSectionsDto>(ErrorKind.NotFound, "section-not-found");
        }

        if (request.Query is { } text)
        {
            var scope = sections.Where(s => request.Section is null || s.Key == request.Section).Select(s => (s.Key, s.Heading, s.Text));
            var hits = FilingSearch.Search(scope, text).Select(m => new FilingPassageDto(m.SectionKey, m.Heading, m.Part, m.Parts, m.Excerpt, TokenEstimate.Of(m.Excerpt))).ToList();

            return Result.Ok(new FilingSectionsDto(instrument.Key, instrument.Name, "search", reference, info, hits));
        }

        if (request.Section is null)
        {
            return Result.Ok(new FilingSectionsDto(instrument.Key, instrument.Name, "list", reference, info, []));
        }

        var section = sections.First(s => s.Key == request.Section);
        var parts = FilingTextChunker.Chunk(section.Text);
        if (request.Part > parts.Count)
        {
            return Result.Fail<FilingSectionsDto>(ErrorKind.Invalid, "invalid-part");
        }

        var part = parts[request.Part - 1];

        return Result.Ok(new FilingSectionsDto(instrument.Key, instrument.Name, "section", reference, info, [new FilingPassageDto(section.Key, section.Heading, request.Part, parts.Count, part, TokenEstimate.Of(part))]));
    }
}
