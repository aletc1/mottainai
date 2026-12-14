using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>Sets a company's sector (and optionally its industry) by hand, from the application's taxonomy. A person's correction always wins over an automatic source and a refresh never overwrites it.</summary>
public sealed record SetInstrumentClassification(string Key, string SectorKey, string? IndustryKey) : IRequest<SetInstrumentClassification, ValueTask<Result>>;
