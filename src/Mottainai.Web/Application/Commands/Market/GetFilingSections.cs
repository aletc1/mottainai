using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>
/// The text of a company's latest stored annual report (INV-5): with neither a section nor a query, the list of its sections; with a section, that section in parts under a token budget
/// (<c>Part</c> from 1); with a query, the best passages by words (inside the section when one is given). Reads stored data only, never a source, and never bank data.
/// </summary>
public sealed record GetFilingSections(string Key, string? Section, string? Query, int Part = 1) : IRequest<GetFilingSections, ValueTask<Result<FilingSectionsDto>>>;
