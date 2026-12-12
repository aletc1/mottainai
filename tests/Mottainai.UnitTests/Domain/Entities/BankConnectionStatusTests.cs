using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.UnitTests.Domain.Entities;

public class BankConnectionStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static BankConnection Connection(ConnectionStatus status, DateTimeOffset? validUntil) =>
        new() { AspspName = "Mock ASPSP", AspspCountry = "ES", Status = status, ValidUntil = validUntil };

    [Theory]
    [InlineData(60, ConnectionStatus.Active)]
    [InlineData(15, ConnectionStatus.Active)]
    [InlineData(14, ConnectionStatus.Expiring)]
    [InlineData(1, ConnectionStatus.Expiring)]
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

    [Theory]
    [InlineData(ConnectionStatus.Active, 100, true)]
    [InlineData(ConnectionStatus.Active, 3, true)]
    [InlineData(ConnectionStatus.Active, -1, false)]
    [InlineData(ConnectionStatus.Revoked, 100, false)]
    [InlineData(ConnectionStatus.Error, 100, false)]
    public void OnlyAnActiveOrExpiringConnection_CanImport(ConnectionStatus status, int daysLeft, bool usable) =>
        Connection(status, Now.AddDays(daysLeft)).IsUsableAt(Now).ShouldBe(usable);
}
