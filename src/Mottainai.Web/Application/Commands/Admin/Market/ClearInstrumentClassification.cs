using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>Removes a person's correction of a company's sector; the next fundamentals refresh classifies it from the sources again. An automatic classification is not touched.</summary>
public sealed record ClearInstrumentClassification(string Key) : IRequest<ClearInstrumentClassification, ValueTask<Result>>;
