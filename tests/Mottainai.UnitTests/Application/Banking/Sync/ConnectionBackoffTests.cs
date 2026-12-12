using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using NSubstitute;

namespace Mottainai.UnitTests.Application.Banking.Sync;

public class ConnectionBackoffTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Base = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan Cap = TimeSpan.FromHours(12);

    private static ISyncSettings Settings()
    {
        var settings = Substitute.For<ISyncSettings>();
        settings.BackoffBase.Returns(Base);
        settings.BackoffCap.Returns(Cap);

        return settings;
    }

    private static BankConnection Connection(int failures = 0) => new() { AspspName = "Mock", AspspCountry = "ES", Status = ConnectionStatus.Active, ConsecutiveFailures = failures };

    [Theory]
    [InlineData(1, 30)]
    [InlineData(2, 60)]
    [InlineData(3, 120)]
    [InlineData(4, 240)]
    [InlineData(5, 480)]
    [InlineData(6, 720)] // capped at 12 h
    [InlineData(40, 720)]
    public void TheWait_DoublesWithEveryFailureInARow_UpToTheCap(int failures, int minutes) =>
        ConnectionBackoff.Delay(failures, Base, Cap).ShouldBe(TimeSpan.FromMinutes(minutes));

    [Theory]
    [InlineData("rate-limited", true)]
    [InlineData("bank-unavailable", true)]
    [InlineData("time-budget", true)]
    [InlineData("session-expired", false)]
    [InlineData("provider-error", false)]
    [InlineData(null, false)]
    public void OnlyFailuresThatMayPass_AreTransient(string? code, bool transient) => ConnectionBackoff.IsTransient(code).ShouldBe(transient);

    [Fact]
    public void ATransientFailure_CountsAndWaits_AndTheBankAskedWaitWinsWhenLonger()
    {
        var connection = Connection();

        ConnectionBackoff.Record(connection, SyncRunStatus.Failed, "rate-limited", sessionEnded: false, retryAfter: TimeSpan.FromHours(3), Now, Settings());

        connection.ConsecutiveFailures.ShouldBe(1);
        connection.NextAttemptAt.ShouldBe(Now.AddHours(3));

        ConnectionBackoff.Record(connection, SyncRunStatus.Partial, "bank-unavailable", sessionEnded: false, retryAfter: null, Now, Settings());

        connection.ConsecutiveFailures.ShouldBe(2);
        connection.NextAttemptAt.ShouldBe(Now.AddHours(1));
    }

    [Fact]
    public void WhatTheBankAsksToWait_IsNeverLongerThanTheCap()
    {
        var connection = Connection();

        ConnectionBackoff.Record(connection, SyncRunStatus.Failed, "rate-limited", sessionEnded: false, retryAfter: TimeSpan.FromDays(3), Now, Settings());

        connection.NextAttemptAt.ShouldBe(Now + Cap);
    }

    [Fact]
    public void AFailureThatIsNotTransient_Counts_ButIsRetriedAtTheNextWindow()
    {
        var connection = Connection();

        ConnectionBackoff.Record(connection, SyncRunStatus.Failed, "provider-error", sessionEnded: false, retryAfter: null, Now, Settings());

        connection.ConsecutiveFailures.ShouldBe(1);
        connection.NextAttemptAt.ShouldBeNull();
    }

    [Fact]
    public void ARunThatImportedSomeAccounts_AndFailsOneForItsOwnReasons_IsNotAFailureOfTheConnection()
    {
        var connection = Connection(failures: 2);

        ConnectionBackoff.Record(connection, SyncRunStatus.Partial, "consent-invalid", sessionEnded: false, retryAfter: null, Now, Settings());

        connection.ConsecutiveFailures.ShouldBe(0);
        connection.NextAttemptAt.ShouldBeNull();
    }

    [Fact]
    public void ASessionThatIsOver_IsNotRetried_AndNotCountedAsAFailure()
    {
        var connection = Connection(failures: 2);
        connection.NextAttemptAt = Now.AddHours(1);

        ConnectionBackoff.Record(connection, SyncRunStatus.Failed, "session-expired", sessionEnded: true, retryAfter: null, Now, Settings());

        connection.NextAttemptAt.ShouldBeNull();
        connection.ConsecutiveFailures.ShouldBe(2);
    }

    [Fact]
    public void ASuccess_ClearsTheFailuresAndTheWait()
    {
        var connection = Connection(failures: 4);
        connection.NextAttemptAt = Now.AddHours(1);

        ConnectionBackoff.Record(connection, SyncRunStatus.Succeeded, null, sessionEnded: false, retryAfter: null, Now, Settings());

        connection.ConsecutiveFailures.ShouldBe(0);
        connection.NextAttemptAt.ShouldBeNull();
    }

    [Fact]
    public void ARunThatNeverStarted_BecauseTheConnectionIsNotUsable_IsNotAFailureOfTheBank()
    {
        var connection = Connection();

        ConnectionBackoff.Record(connection, SyncRunStatus.Failed, "connection-not-usable", sessionEnded: false, retryAfter: null, Now, Settings());

        connection.ConsecutiveFailures.ShouldBe(0);
    }
}
