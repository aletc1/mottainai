using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>The warning checks for the administrator. "Run now" is <c>POST runs</c> with kind Checks.</summary>
public sealed record GetChecksAdmin : IRequest<GetChecksAdmin, ValueTask<Result<ChecksAdminDto>>>
{
    public const int Runs = 12;

    public const int MostAffectedStocks = 20;
}
