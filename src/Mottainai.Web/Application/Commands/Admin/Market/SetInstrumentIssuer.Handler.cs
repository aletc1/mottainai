using System.Text.RegularExpressions;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed partial class SetInstrumentIssuerHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock, ILogger<SetInstrumentIssuerHandler> logger) : IRequestHandler<SetInstrumentIssuer, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(SetInstrumentIssuer request, CancellationToken cancellationToken)
    {
        if (request.Lei is not null && request.SameAsKey is not null)
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-issuer");
        }

        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail(ErrorKind.NotFound, "instrument-not-found");
        }

        string? lei = null;
        if (request.SameAsKey is not null)
        {
            var other = MarketKeys.IsValid(request.SameAsKey) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.SameAsKey, cancellationToken) : null;
            if (other is null)
            {
                return Result.Fail(ErrorKind.NotFound, "instrument-not-found");
            }

            lei = other.IssuerLei;
            if (lei is null)
            {
                return Result.Fail(ErrorKind.Invalid, "issuer-unknown");
            }
        }
        else if (request.Lei is not null)
        {
            lei = request.Lei.Trim().ToUpperInvariant();
            if (!LeiPattern().IsMatch(lei))
            {
                return Result.Fail(ErrorKind.Invalid, "invalid-issuer");
            }
        }

        instrument.IssuerLei = lei;
        instrument.IssuerOrigin = lei is null ? null : IssuerOrigin.Manual;
        instrument.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        logger.Override(current.UserId, "issuer", instrument.Id);

        return Result.Ok();
    }

    [GeneratedRegex("^[A-Z0-9]{20}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex LeiPattern();
}
