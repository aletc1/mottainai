using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>A stock's annual accounts, the snapshot of its size and valuation and its sector (INV-4). It loads what is missing or stale, bounded like the asset page, and answers with what is stored if the source fails.</summary>
public sealed record GetFundamentals(string Key, string? Currency) : IRequest<GetFundamentals, ValueTask<Result<FundamentalsDetailDto>>>;
