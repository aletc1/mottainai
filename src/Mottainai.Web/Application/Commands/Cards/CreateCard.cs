using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Cards;

/// <summary>A card whose movements will be imported from files and whose bill is charged to <paramref name="SettlementAccountId"/>. It counts nothing until a statement is imported.</summary>
public sealed record CreateCard(Guid SettlementAccountId, string Name, string SettlementText) : IRequest<CreateCard, ValueTask<Result<Guid>>>;
