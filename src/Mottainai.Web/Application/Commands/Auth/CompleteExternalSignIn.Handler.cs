using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Invitations;

namespace Mottainai.Web.Application.Commands.Auth;

public sealed partial class CompleteExternalSignInHandler(
    IAppDbContext db,
    IUserAccountStore users,
    IPreTenantLookups lookups,
    ITenantScopeFactory scopes,
    IAuthSettings settings,
    TimeProvider clock,
    ILogger<CompleteExternalSignInHandler> logger) : IRequestHandler<CompleteExternalSignIn, ValueTask<SignInResult>>
{
    public async ValueTask<SignInResult> Handle(CompleteExternalSignIn request, CancellationToken cancellationToken)
    {
        var identity = request.Identity;
        if (!AuthProviders.IsKnown(identity.Provider) || string.IsNullOrWhiteSpace(identity.Key))
        {
            return Reject(identity.Provider, "invalid-identity");
        }

        var result = request.Intent switch
        {
            LinkProviderIntent link => await LinkAsync(identity, link, cancellationToken),
            AcceptInvitationIntent accept => await AcceptInvitationAsync(identity, accept, cancellationToken),
            _ => await SignInAsync(identity, cancellationToken),
        };

        if (result.Outcome == SignInOutcome.Rejected)
        {
            // An unknown identity has no tenant, so this cannot go to audit_log: a structured log with the provider and a code only.
            LogRejected(identity.Provider, result.Reason ?? "unknown");
        }

        return result;
    }

    private async Task<SignInResult> SignInAsync(ExternalIdentity identity, CancellationToken cancellationToken)
    {
        var userId = await users.FindUserIdByLoginAsync(identity.Provider, identity.Key, cancellationToken);
        if (userId is null)
        {
            return await PromotePlatformAdminAsync(identity, cancellationToken);
        }

        var membership = await lookups.FindMembershipAsync(userId.Value, cancellationToken);
        var isAdmin = await users.IsPlatformAdminAsync(userId.Value, cancellationToken);
        if (membership is null && !isAdmin)
        {
            return SignInResult.Rejected("no-membership");
        }

        if (membership is not null)
        {
            await AuditAsync(membership.TenantId, AuditEntries.Create(userId, "auth.signin.succeeded", clock.GetUtcNow(), details: new { provider = identity.Provider }), cancellationToken);
        }

        return new SignInResult(SignInOutcome.SignedIn, userId, membership?.TenantId, null);
    }

    /// <summary>The only e-mail-based path, and fenced: see <see cref="PlatformAdminNomination"/>. Once an administrator exists it can never create another.</summary>
    private async Task<SignInResult> PromotePlatformAdminAsync(ExternalIdentity identity, CancellationToken cancellationToken)
    {
        if (!PlatformAdminNomination.IsNominated(identity, settings.PlatformAdminEmails) || await users.AnyPlatformAdminAsync(cancellationToken))
        {
            return SignInResult.Rejected("not-invited");
        }

        var userId = users.AddUser(identity);
        users.AddLogin(userId, identity);
        users.AddPlatformAdmin(userId);
        await db.SaveChangesAsync(cancellationToken);

        LogPromoted(identity.Provider, userId);
        return new SignInResult(SignInOutcome.SignedIn, userId, null, null);
    }

    private async Task<SignInResult> AcceptInvitationAsync(ExternalIdentity identity, AcceptInvitationIntent intent, CancellationToken cancellationToken)
    {
        if (await users.FindUserIdByLoginAsync(identity.Provider, identity.Key, cancellationToken) is not null)
        {
            return SignInResult.Rejected("already-registered");
        }

        if (!InvitationToken.LooksValid(intent.Token))
        {
            return SignInResult.Rejected("invitation-invalid");
        }

        var now = clock.GetUtcNow();
        var info = await lookups.FindInvitationAsync(InvitationToken.Hash(intent.Token), cancellationToken);
        if (info is null || info.State != Domain.Enums.InvitationState.Pending || now >= info.ExpiresAt)
        {
            return SignInResult.Rejected("invitation-invalid");
        }

        // Only a sanity check, and only when the provider vouches for the address: a different verified e-mail is probably the wrong account.
        if (!string.IsNullOrWhiteSpace(info.EmailHint) && identity.EmailVerified && identity.Email is not null
            && !string.Equals(info.EmailHint.Trim(), identity.Email.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return SignInResult.Rejected("invitation-email-mismatch");
        }

        using var scope = scopes.BeginTenantScope(info.TenantId);

        var invitation = await db.Invitations.SingleOrDefaultAsync(i => i.Id == info.Id, cancellationToken);
        if (invitation is null || !invitation.CanBeAcceptedAt(now))
        {
            return SignInResult.Rejected("invitation-invalid");
        }

        var userId = users.AddUser(identity);
        users.AddLogin(userId, identity);
        db.TenantMembers.Add(new TenantMember { UserId = userId, Role = invitation.Role });
        invitation.AcceptedAt = now;
        invitation.AcceptedByUserId = userId;
        db.AuditLog.Add(AuditEntries.Create(userId, "invitation.accepted", now, nameof(Invitation), invitation.Id.ToString(), new { provider = identity.Provider, role = invitation.Role.ToString() }));
        db.AuditLog.Add(AuditEntries.Create(userId, "auth.signin.succeeded", now, details: new { provider = identity.Provider }));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Two people used the same link at the same moment: the row version lets exactly one win.
            return SignInResult.Rejected("invitation-invalid");
        }
        catch (DbUpdateException)
        {
            return SignInResult.Rejected("identity-in-use");
        }

        return new SignInResult(SignInOutcome.SignedIn, userId, info.TenantId, null);
    }

    private async Task<SignInResult> LinkAsync(ExternalIdentity identity, LinkProviderIntent intent, CancellationToken cancellationToken)
    {
        if (intent.SessionUserId != intent.UserId)
        {
            return SignInResult.Rejected("link-session-mismatch");
        }

        if (await users.FindUserIdByLoginAsync(identity.Provider, identity.Key, cancellationToken) is not null)
        {
            return SignInResult.Rejected("identity-in-use");
        }

        if (await users.HasLoginForProviderAsync(intent.UserId, identity.Provider, cancellationToken))
        {
            return SignInResult.Rejected("provider-already-linked");
        }

        users.AddLogin(intent.UserId, identity);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return SignInResult.Rejected("identity-in-use");
        }

        var membership = await lookups.FindMembershipAsync(intent.UserId, cancellationToken);
        if (membership is not null)
        {
            await AuditAsync(membership.TenantId, AuditEntries.Create(intent.UserId, "provider.linked", clock.GetUtcNow(), details: new { provider = identity.Provider }), cancellationToken);
        }

        return new SignInResult(SignInOutcome.Linked, intent.UserId, membership?.TenantId, null);
    }

    private async Task AuditAsync(Guid tenantId, AuditEntry entry, CancellationToken cancellationToken)
    {
        using var scope = scopes.BeginTenantScope(tenantId);
        db.AuditLog.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static SignInResult Reject(string provider, string reason) => SignInResult.Rejected(provider + ":" + reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in rejected: provider {Provider}, reason {Reason}.")]
    private partial void LogRejected(string provider, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Platform administrator promoted: provider {Provider}, user {UserId}.")]
    private partial void LogPromoted(string provider, Guid userId);
}
