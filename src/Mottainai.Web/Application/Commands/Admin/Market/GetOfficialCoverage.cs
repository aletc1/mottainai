using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>How far the official accounts (INV-5) reach, who is left unlinked, and how Yahoo compares with them. Global reference data, administrator only.</summary>
public sealed record GetOfficialCoverage : IRequest<GetOfficialCoverage, ValueTask<OfficialCoverageDto>>
{
    public const int UnlinkedPerRegion = 25;
}
