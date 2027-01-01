using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Cards;

/// <summary>Removes an imported card and everything it brought; its bills count again. Only a family Owner may.</summary>
public sealed record DeleteCard(Guid CardId) : IRequest<DeleteCard, ValueTask<Result>>;
