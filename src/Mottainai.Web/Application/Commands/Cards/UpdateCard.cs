using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Cards;

/// <summary>Changes a card's name, how its bill is recognised and its two dates; the bill's charges are linked again at once. The dates go together, or not at all.</summary>
public sealed record UpdateCard(Guid CardId, string Name, string SettlementText, DateOnly? PurchasesFrom, DateOnly? ChargesIgnoredFrom) : IRequest<UpdateCard, ValueTask<Result>>;
