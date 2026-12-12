using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.UnitTests.Domain.Entities;

public class BankConnectionStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static BankConnection Connection(ConnectionStatus status, DateTimeOffset? validUntil, int failures = 0, DateTimeOffset? nextAttempt = null) =>
        new() { AspspName = "Mock ASPSP", AspspCountry = "ES", Status = status, ValidUntil = validUntil, ConsecutiveFailures = failures, NextAttemptAt = nextAttempt };

    [Theory]
    [InlineData(60, ConnectionStatus.Active)]
    [InlineData(15, ConnectionStatus.Active)]
    [InlineData(14, ConnectionStatus.Expiring)]
    [InlineData(4, ConnectionStatus.Expiring)]
    [InlineData(3, ConnectionStatus.ExpiringSoon)]
    [InlineData(1, ConnectionStatus.ExpiringSoon)]
    [InlineData(0, ConnectionStatus.Expired)]
    [InlineData(-3, ConnectionStatus.Expired)]
    public void AnActiveConnection_IsShownAsExpiringOrExpired_FromItsConsentDate(int daysLeft, ConnectionStatus expected) =>
        Connection(ConnectionStatus.Active, Now.AddDays(daysLeft)).StatusAt(Now).ShouldBe(expected);

    [Theory]
    [InlineData(ConnectionStatus.Revoked)]
    [InlineData(ConnectionStatus.Error)]
    [InlineData(ConnectionStatus.Expired)]
    public void AConnectionThatIsNotActive_KeepsItsStatus_WhateverTheDate(ConnectionStatus status) =>
        Connection(status, Now.AddDays(100)).StatusAt(Now).ShouldBe(status);

    [Fact]
    public void ANeverDatedConnection_IsActive() => Connection(ConnectionStatus.Active, null).StatusAt(Now).ShouldBe(ConnectionStatus.Active);

    [Fact]
    public void WaitingForTheBackoff_IsShownAsRateLimited_UntilItPasses()
    {
        var connection = Connection(ConnectionStatus.Active, Now.AddDays(100), failures: 1, nextAttempt: Now.AddHours(1));

        connection.StatusAt(Now).ShouldBe(ConnectionStatus.RateLimited);
        connection.StatusAt(Now.AddHours(2)).ShouldBe(ConnectionStatus.Active);
    }

    [Fact]
    public void FailuresInARow_ShowAsError_EvenWhileWaitingForTheBackoff() =>
        Connection(ConnectionStatus.Active, Now.AddDays(100), failures: BankConnection.FailuresForAttention, nextAttempt: Now.AddHours(1)).StatusAt(Now).ShouldBe(ConnectionStatus.Error);

    [Fact]
    public void TheStatusPriority_IsRevokedExpiredErrorRateLimitedExpiringSoon()
    {
        Connection(ConnectionStatus.Revoked, Now.AddDays(-1), failures: 5).StatusAt(Now).ShouldBe(ConnectionStatus.Revoked);
        Connection(ConnectionStatus.Active, Now.AddDays(-1), failures: 5).StatusAt(Now).ShouldBe(ConnectionStatus.Expired);
        Connection(ConnectionStatus.Active, Now.AddDays(2), nextAttempt: Now.AddHours(1)).StatusAt(Now).ShouldBe(ConnectionStatus.RateLimited);
    }

    [Theory]
    [InlineData(ConnectionStatus.Active, 100, true)]
    [InlineData(ConnectionStatus.Active, 3, true)]
    [InlineData(ConnectionStatus.Active, -1, false)]
    [InlineData(ConnectionStatus.Revoked, 100, false)]
    [InlineData(ConnectionStatus.Error, 100, false)]
    public void OnlyAnActiveConnectionWithinItsConsent_CanImport(ConnectionStatus status, int daysLeft, bool usable) =>
        Connection(status, Now.AddDays(daysLeft)).IsUsableAt(Now).ShouldBe(usable);

    [Fact]
    public void AConnectionShownAsErrorOnlyForItsFailures_CanStillImport_SoItCanRecover() =>
        Connection(ConnectionStatus.Active, Now.AddDays(100), failures: 10, nextAttempt: Now.AddHours(1)).IsUsableAt(Now).ShouldBeTrue();
}
