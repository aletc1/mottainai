using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>
/// Sets the issuer of a stock by hand, which is what groups the share classes of one company: either its LEI, or <c>SameAsKey</c> (the key of another instrument, whose LEI is copied). Giving neither hands the stock
/// back to GLEIF. A LEI set by hand is never replaced by the weekly GLEIF run.
/// </summary>
public sealed record SetInstrumentIssuer(string Key, string? Lei, string? SameAsKey) : IRequest<SetInstrumentIssuer, ValueTask<Result>>;
