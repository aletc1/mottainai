using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;

namespace Mottainai.Web.Application.Commands.Invitations;

public sealed class ListInvitationsHandler(IAppDbContext db, TimeProvider clock)
    : IRequestHandler<ListInvitations, ValueTask<IReadOnlyList<InvitationDto>>>
{
    public async ValueTask<IReadOnlyList<InvitationDto>> Handle(ListInvitations request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var rows = await db.Invitations.OrderByDescending(i => i.CreatedAt).Take(50).ToListAsync(cancellationToken);

        return rows.Select(i => new InvitationDto(i.Id, i.Role.ToString(), i.EmailHint, i.CreatedAt, i.ExpiresAt, i.StateAt(now).ToString())).ToList();
    }
}
