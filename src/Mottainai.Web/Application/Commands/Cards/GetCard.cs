using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Cards;

public sealed record GetCard(Guid CardId) : IRequest<GetCard, ValueTask<Result<CardDto>>>;
