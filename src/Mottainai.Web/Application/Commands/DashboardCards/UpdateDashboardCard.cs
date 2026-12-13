using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.DashboardCards;

/// <summary>Changes a card: a new <paramref name="Title"/>, and/or <paramref name="Rows"/> (which replace all its rows). A null leaves that part as it is.</summary>
public sealed record UpdateDashboardCard(Guid Id, string? Title, IReadOnlyList<DashboardCardRowInput>? Rows, ChangeOrigin Origin) : IRequest<UpdateDashboardCard, ValueTask<Result>>;
