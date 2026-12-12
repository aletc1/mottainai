using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Attention;

/// <summary>What needs a person in the family right now (docs/sync.md): a connection to reconnect, one that is expiring or failing, movements to review. Computed on request, never stored.</summary>
public sealed record GetAttention : IRequest<GetAttention, ValueTask<IReadOnlyList<AttentionItemDto>>>;
