using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>Sets the risk-free reference the implied-return check compares with (for example the 12-month Treasury bill yield, a fraction: 0.025 is 2.5 %), with its label and the date it is from. Every setting is kept.</summary>
public sealed record SetCheckReference(decimal Rate, string Label, DateOnly AsOf) : IRequest<SetCheckReference, ValueTask<Result>>
{
    public const decimal MinRate = -0.05m;

    public const decimal MaxRate = 0.30m;

    public const int MaxLabelLength = 120;
}
