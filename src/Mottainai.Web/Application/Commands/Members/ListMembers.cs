using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Members;

public sealed record ListMembers : IRequest<ListMembers, ValueTask<IReadOnlyList<MemberDto>>>;
