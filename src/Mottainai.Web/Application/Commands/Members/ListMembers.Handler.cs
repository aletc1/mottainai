using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;

namespace Mottainai.Web.Application.Commands.Members;

public sealed class ListMembersHandler(IAppDbContext db, IUserAccountStore users, ICurrentUser current)
    : IRequestHandler<ListMembers, ValueTask<IReadOnlyList<MemberDto>>>
{
    public async ValueTask<IReadOnlyList<MemberDto>> Handle(ListMembers request, CancellationToken cancellationToken)
    {
        var members = await db.TenantMembers.OrderBy(m => m.CreatedAt).ToListAsync(cancellationToken);
        var people = (await users.GetUsersAsync(members.Select(m => m.UserId).ToList(), cancellationToken)).ToDictionary(u => u.Id);

        return members
            .Select(m =>
            {
                people.TryGetValue(m.UserId, out var person);
                return new MemberDto(m.UserId, person?.DisplayName, person?.Email, m.Role.ToString(), person?.Providers ?? [], m.CreatedAt, m.UserId == current.UserId);
            })
            .ToList();
    }
}
