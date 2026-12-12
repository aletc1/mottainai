using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.Invitations;

namespace Mottainai.UnitTests.Domain.Invitations;

public class InvitationTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static Invitation NewInvitation(Action<Invitation>? change = null)
    {
        var invitation = new Invitation { TokenHash = InvitationToken.Generate().Hash, Role = MemberRole.Member, CreatedAt = Now, ExpiresAt = Now.AddHours(72) };
        change?.Invoke(invitation);
        return invitation;
    }

    [Fact]
    public void ATokenIs256BitsOfBase64Url_AndLooksValid()
    {
        var (token, hash) = InvitationToken.Generate();

        token.Length.ShouldBe(43);
        InvitationToken.LooksValid(token).ShouldBeTrue();
        hash.Length.ShouldBe(32);
        InvitationToken.Hash(token).ShouldBe(hash);
    }

    [Fact]
    public void TokensAreUnique() =>
        Enumerable.Range(0, 200).Select(_ => InvitationToken.Generate().Token).Distinct().Count().ShouldBe(200);

    [Fact]
    public void TheHashIsNotTheToken_SoADatabaseLeakIsNotALink()
    {
        var (token, hash) = InvitationToken.Generate();

        Convert.ToBase64String(hash).ShouldNotContain(token);
    }

    [Fact]
    public void ATamperedToken_HasAnotherHash_AndFailsTheShapeCheckWhenTruncated()
    {
        var (token, hash) = InvitationToken.Generate();
        var tampered = (token[0] == 'A' ? 'B' : 'A') + token[1..];

        InvitationToken.Hash(tampered).ShouldNotBe(hash);
        InvitationToken.LooksValid(token[..^1]).ShouldBeFalse();
        InvitationToken.LooksValid(token + "x").ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("abcdefghijklmnopqrstuvwxyzabcdefghijklmnopq+")]
    [InlineData("abcdefghijklmnopqrstuvwxyzabcdefghijklmnopq=")]
    public void MalformedTokens_AreRejectedWithoutALookup(string? token) => InvitationToken.LooksValid(token).ShouldBeFalse();

    [Fact]
    public void APendingInvitation_CanBeAccepted_UntilItExpires()
    {
        var invitation = NewInvitation();

        invitation.CanBeAcceptedAt(Now.AddHours(71)).ShouldBeTrue();
        invitation.CanBeAcceptedAt(Now.AddHours(72)).ShouldBeFalse();
        invitation.StateAt(Now.AddHours(73)).ShouldBe(InvitationState.Expired);
    }

    [Fact]
    public void AnAcceptedInvitation_IsSingleUse() =>
        NewInvitation(i => i.AcceptedAt = Now.AddHours(1)).CanBeAcceptedAt(Now.AddHours(2)).ShouldBeFalse();

    [Fact]
    public void ARevokedInvitation_CannotBeAccepted()
    {
        var invitation = NewInvitation(i => i.RevokedAt = Now.AddHours(1));

        invitation.CanBeAcceptedAt(Now.AddHours(2)).ShouldBeFalse();
        invitation.StateAt(Now.AddHours(2)).ShouldBe(InvitationState.Revoked);
    }
}
