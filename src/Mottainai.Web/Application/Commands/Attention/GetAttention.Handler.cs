using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Attention;

public sealed class GetAttentionHandler(IAppDbContext db, TimeProvider clock) : IRequestHandler<GetAttention, ValueTask<IReadOnlyList<AttentionItemDto>>>
{
    public async ValueTask<IReadOnlyList<AttentionItemDto>> Handle(GetAttention request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var items = new List<AttentionItemDto>();

        // A connection a person revoked on purpose needs nothing; one the bank revoked (session-revoked) does.
        foreach (var connection in await db.BankConnections.OrderBy(c => c.AspspName).ThenBy(c => c.CreatedAt).ToListAsync(cancellationToken))
        {
            var status = connection.StatusAt(now);
            switch (status)
            {
                case ConnectionStatus.Expired:
                case ConnectionStatus.Revoked when connection.LastErrorCode == "session-revoked":
                    items.Add(new AttentionItemDto("reconnect", "urgent", connection.Id, connection.AspspName, null, connection.LastErrorCode, null));
                    break;
                case ConnectionStatus.ExpiringSoon or ConnectionStatus.Expiring:
                    items.Add(new AttentionItemDto("expiring", status == ConnectionStatus.ExpiringSoon ? "urgent" : "warning", connection.Id, connection.AspspName, DaysLeft(connection.ValidUntil, now), null, null));
                    break;
                case ConnectionStatus.Error:
                    items.Add(new AttentionItemDto("failing", "urgent", connection.Id, connection.AspspName, null, connection.LastErrorCode, connection.ConsecutiveFailures));
                    break;
            }
        }

        var missing = await db.Transactions.CountAsync(t => t.Status == TransactionStatus.Booked && t.MissingFromSourceAt != null, cancellationToken);
        if (missing > 0)
        {
            items.Add(new AttentionItemDto("review", "warning", null, null, null, null, missing));
        }

        return items;
    }

    private static int? DaysLeft(DateTimeOffset? until, DateTimeOffset now) => until is { } end ? Math.Max(0, (int)Math.Ceiling((end - now).TotalDays)) : null;
}
