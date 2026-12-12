using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Commands.Connectors;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed class ListAspspsHandler(IAppDbContext db, ICurrentUser current, AspspCatalog catalog)
    : IRequestHandler<ListAspsps, ValueTask<Result<IReadOnlyList<AspspDto>>>>
{
    public async ValueTask<Result<IReadOnlyList<AspspDto>>> Handle(ListAspsps request, CancellationToken cancellationToken)
    {
        var country = request.Country?.Trim().ToUpperInvariant() ?? "";
        if (country.Length != 2 || !country.All(char.IsAsciiLetterUpper))
        {
            return Result.Fail<IReadOnlyList<AspspDto>>(ErrorKind.Invalid, "invalid-country");
        }

        var connector = await db.EbApplications.SingleOrDefaultAsync(a => a.Id == request.ConnectorId && a.Status == EbApplicationStatus.Active, cancellationToken);
        if (connector is null)
        {
            return Result.Fail<IReadOnlyList<AspspDto>>(ErrorKind.NotFound, "connector-not-found");
        }

        // Restricted mode only reaches the accounts its owner linked in the Control Panel, so a connector is used by its owner.
        if (!ConnectorRules.IsOperatedBy(connector, current.UserId))
        {
            return Result.Fail<IReadOnlyList<AspspDto>>(ErrorKind.Forbidden, "not-connector-owner");
        }

        try
        {
            var banks = await catalog.ListAsync(connector, country, cancellationToken);

            return Result.Ok<IReadOnlyList<AspspDto>>(banks
                .OrderBy(b => b.Ref.Name, StringComparer.OrdinalIgnoreCase)
                .Select(b => new AspspDto(b.Ref.Name, b.Ref.Country, b.LogoUrl, b.PsuTypes, b.MaximumConsentValidity is { } validity ? (int)validity.TotalDays : null, b.RequiredPsuHeaders.Count > 0))
                .ToList());
        }
        catch (BankProviderException exception)
        {
            return ConnectorFailures.From<IReadOnlyList<AspspDto>>(exception);
        }
    }
}
