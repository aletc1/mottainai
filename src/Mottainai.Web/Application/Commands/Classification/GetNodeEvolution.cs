using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Classification;

/// <summary>A node's series by month or year, optionally with each bucket split by the node's direct children. Read-only.</summary>
public sealed record GetNodeEvolution(TotalsScope Scope, string? Granularity, bool Breakdown) : IRequest<GetNodeEvolution, ValueTask<Result<NodeEvolutionDto>>>;
