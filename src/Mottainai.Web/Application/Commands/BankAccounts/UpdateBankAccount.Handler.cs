using DispatchR;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.BankAccounts;

public sealed class UpdateBankAccountHandler(IAppDbContext db, IMediator mediator, ICurrentUser current, TimeProvider clock) : IRequestHandler<UpdateBankAccount, ValueTask<Result>>
{
    private const int MaxAlias = 200;

    public async ValueTask<Result> Handle(UpdateBankAccount request, CancellationToken cancellationToken)
    {
        var alias = string.IsNullOrWhiteSpace(request.Alias) ? null : request.Alias.Trim();
        if (alias is { Length: > MaxAlias } || !Enum.TryParse<AccountKind>(request.Kind, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-account");
        }

        var account = await db.BankAccounts.SingleOrDefaultAsync(a => a.Id == request.BankAccountId, cancellationToken);
        if (account is null)
        {
            return Result.Fail(ErrorKind.NotFound, "account-not-found");
        }

        // An imported card stays a card: nothing else could be done with its file imports.
        if (account.BankConnectionId is null && kind != AccountKind.Card)
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-account");
        }

        account.DisplayName = alias;
        account.Kind = kind;
        account.IsActive = request.IsActive;

        try
        {
            // The holders and the account change are saved together by the one context.
            await mediator.Send(new SetAccountHolders(account.Id, request.Holders), cancellationToken);
        }
        catch (ArgumentException)
        {
            // Not a member of this family, or shares that do not add up to one.
            return Result.Fail(ErrorKind.Invalid, "invalid-holders");
        }

        db.AuditLog.Add(AuditEntries.Create(current.UserId, "account.updated", clock.GetUtcNow(), nameof(Domain.Entities.BankAccount), account.Id.ToString(), new { active = request.IsActive, kind = kind.ToString(), holders = request.Holders.Count }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }
}
