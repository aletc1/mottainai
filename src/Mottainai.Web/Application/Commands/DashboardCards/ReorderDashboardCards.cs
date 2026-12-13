using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.DashboardCards;

/// <summary>Puts the cards named in <paramref name="Order"/> first, in that order; any card not named keeps its relative place after them.</summary>
public sealed record ReorderDashboardCards(IReadOnlyList<Guid> Order, ChangeOrigin Origin) : IRequest<ReorderDashboardCards, ValueTask<Result>>;
