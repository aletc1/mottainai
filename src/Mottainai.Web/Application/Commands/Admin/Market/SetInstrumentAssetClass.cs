using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>Sets the class of an instrument by hand (<c>stock|etp|crypto|index|commodity|cash|other</c>). The weekly catalogue refresh never overwrites it.</summary>
public sealed record SetInstrumentAssetClass(string Key, string AssetClass) : IRequest<SetInstrumentAssetClass, ValueTask<Result>>;
