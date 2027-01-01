using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application;
using Mottainai.Web.Application.Abstractions;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Application.Cards;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.Tenants;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;
using Mottainai.Web.Infrastructure.Persistence;
using Mottainai.Web.Infrastructure.Persistence.Seeds;
using Mottainai.Web.Infrastructure.Security;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>A clock a test can move, for draft expiry.</summary>
public sealed class MutableClock : TimeProvider
{
    // Whole seconds: PostgreSQL keeps microseconds and a DateTimeOffset has 100 ns ticks, so a value read back would differ from the one written in its last digits.
    public DateTimeOffset Now { get; set; } = new(DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class TestClassificationSettings : IClassificationSettings
{
    public TimeSpan DraftLifetime { get; set; } = TimeSpan.FromMinutes(15);

    public int MaxUi { get; set; } = 50_000;

    public int MaxMcp { get; set; } = 2_000;

    public int MaxItems(ChangeOrigin origin) => origin switch { ChangeOrigin.Mcp => MaxMcp, ChangeOrigin.Ui => MaxUi, _ => int.MaxValue };
}

/// <summary>One family with the whole category template and the seed rules, one account, and the real application services behind the real mediator, on a real database.</summary>
public sealed class ClassificationHarness : IAsyncDisposable
{
    public static readonly string TestHmacKey = Convert.ToBase64String(new byte[32].Select((_, i) => (byte)(i + 11)).ToArray());

    private readonly ServiceProvider _services;

    private ClassificationHarness(TestDatabase database, Guid tenantId, Guid userId, Guid accountId, Guid connectionId, MutableClock clock, TestClassificationSettings settings, IIbanHasher hasher, ServiceProvider services)
    {
        (Database, TenantId, UserId, AccountId, ConnectionId, Clock, Settings, Hasher, _services) = (database, tenantId, userId, accountId, connectionId, clock, settings, hasher, services);
    }

    public TestDatabase Database { get; }

    public Guid TenantId { get; }

    public Guid UserId { get; }

    public Guid AccountId { get; }

    public Guid ConnectionId { get; }

    public MutableClock Clock { get; }

    public TestClassificationSettings Settings { get; }

    public IIbanHasher Hasher { get; }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<ClassificationHarness> CreateAsync(TestDatabase database, string name = "Harness")
    {
        var clock = new MutableClock();
        var settings = new TestClassificationSettings();
        var hasher = new HmacIbanHasher(Options.Create(new IbanHashOptions { HmacKey = TestHmacKey }));

        await using (var seed = database.NewContext())
        {
            await MccSeeder.ApplyAsync(seed, Ct); // the migrate verb does this in production; the test database is only migrated
        }

        Guid tenantId;
        await using (var db = database.NewContext())
        {
            tenantId = await new CreateTenantHandler(db, database.Tenancy, TimeProvider.System).Handle(new CreateTenant(name), Ct);
        }

        var user = TenantTestData.NewUser($"{name}-{Guid.NewGuid():N}");
        Guid accountId;
        Guid connectionId;
        using (database.AsSystem())
        {
            await using var db = database.NewContext();
            db.Users.Add(user);
            await db.SaveChangesAsync(Ct);
        }

        using (database.AsTenant(tenantId))
        {
            await using var db = database.NewContext();
            db.TenantMembers.Add(new TenantMember { UserId = user.Id, Role = MemberRole.Owner });
            var application = new EbApplication { EbAppId = $"app-{Guid.NewGuid():N}", DisplayName = "Connector", OwnerUserId = user.Id, AccountCapacity = 5, Status = EbApplicationStatus.Active };
            db.EbApplications.Add(application);
            await db.SaveChangesAsync(Ct);
            var connection = new BankConnection { EbApplicationId = application.Id, OwnerUserId = user.Id, AspspName = "Fixture Bank", AspspCountry = "ES", Status = ConnectionStatus.Active };
            db.BankConnections.Add(connection);
            await db.SaveChangesAsync(Ct);
            var account = TenantTestData.NewAccount(connection.Id, $"hash-{Guid.NewGuid():N}", "ES9121000418450200051332", hasher.Hash("ES9121000418450200051332"));
            db.BankAccounts.Add(account);
            db.BankAccountHolders.Add(new BankAccountHolder { BankAccountId = account.Id, UserId = user.Id, Share = 1m });
            await db.SaveChangesAsync(Ct);
            accountId = account.Id;
            connectionId = connection.Id;
        }

        var services = new ServiceCollection()
            .AddSingleton<ITenantScopeFactory>(database.Tenancy)
            .AddSingleton<ITenantContext>(database.Tenancy)
            .AddSingleton<TimeProvider>(clock)
            .AddSingleton<IClassificationSettings>(settings)
            .AddSingleton<IIbanHasher>(hasher)
            .AddSingleton<ICurrentUser>(new TestCurrentUser(user.Id, tenantId))
            .AddSingleton<ICardStatementReader, LineCardStatementReader>()
            .AddScoped(_ => database.NewContext())
            .AddScoped<IAppDbContext>(sp => sp.GetRequiredService<MottainaiDbContext>())
            .AddLogging()
            .AddApplication()
            .BuildServiceProvider();

        return new ClassificationHarness(database, tenantId, user.Id, accountId, connectionId, clock, settings, hasher, services);
    }

    /// <summary>Runs one request in its own scope and context, as the family (the tenant scope is open for the call).</summary>
    public async Task<T> AskAsync<T>(Func<IMediator, ValueTask<T>> request)
    {
        using var tenant = Database.AsTenant(TenantId);
        await using var scope = _services.CreateAsyncScope();

        return await request(scope.ServiceProvider.GetRequiredService<IMediator>());
    }

    /// <summary>Runs code against a service of the application, in the family's scope.</summary>
    public async Task<T> WithServiceAsync<TService, T>(Func<TService, Task<T>> action, Guid? asTenant = null)
        where TService : notnull
    {
        using var tenant = Database.AsTenant(asTenant ?? TenantId);
        await using var scope = _services.CreateAsyncScope();

        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>The post-sync hook, as the import runs it for the account.</summary>
    public Task RunPostSyncAsync(Guid? syncRunId, params Guid[] transactionIds) => RunPostSyncForAsync(AccountId, syncRunId, transactionIds);

    /// <summary>The post-sync hook for any account of the family (a transfer has a leg in each of two).</summary>
    public async Task RunPostSyncForAsync(Guid accountId, Guid? syncRunId, params Guid[] transactionIds)
    {
        using var tenant = Database.AsTenant(TenantId);
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPostSyncPipeline>().RunAsync(accountId, transactionIds, syncRunId, Ct);
    }

    /// <summary>A second account of the family, on the same connection.</summary>
    public async Task<Guid> AddAccountAsync()
    {
        using var tenant = Database.AsTenant(TenantId);
        await using var db = Database.NewContext();
        var account = TenantTestData.NewAccount(ConnectionId, $"hash-{Guid.NewGuid():N}", "ES7921000813610123456789", Hasher.Hash("ES7921000813610123456789"));
        db.BankAccounts.Add(account);
        db.BankAccountHolders.Add(new BankAccountHolder { BankAccountId = account.Id, UserId = UserId, Share = 1m });
        await db.SaveChangesAsync(Ct);

        return account.Id;
    }

    public async Task<T> QueryAsync<T>(Func<MottainaiDbContext, Task<T>> read)
    {
        using var tenant = Database.AsTenant(TenantId);
        await using var db = Database.NewContext();

        return await read(db);
    }

    public async Task<Guid> AddTransactionAsync(string description, decimal amount, string date = "2026-03-10", string? counterparty = null, string? mcc = null, IbanHash? iban = null, TransactionStatus status = TransactionStatus.Booked, string currency = "EUR", Guid? account = null)
    {
        using var tenant = Database.AsTenant(TenantId);
        await using var db = Database.NewContext();
        var transaction = TenantTestData.NewTransaction(account ?? AccountId, Guid.NewGuid().ToString("N"), amount, DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), description, status: status);
        transaction.Amount = new Money(amount, Currency.Of(currency));
        transaction.CounterpartyName = counterparty;
        transaction.Mcc = mcc;
        transaction.CounterpartyIbanHash = iban;
        transaction.MovementType = MovementType.Unknown;
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(Ct);

        return transaction.Id;
    }

    public async Task<Guid> AddSyncRunAsync()
    {
        using var tenant = Database.AsTenant(TenantId);
        await using var db = Database.NewContext();
        var run = new SyncRun { BankConnectionId = ConnectionId, Trigger = SyncTrigger.Scheduled, StartedAt = Clock.Now, Status = SyncRunStatus.Running };
        db.SyncRuns.Add(run);
        await db.SaveChangesAsync(Ct);

        return run.Id;
    }

    public Task<Transaction> TransactionAsync(Guid id) => QueryAsync(db => db.Transactions.AsNoTracking().SingleAsync(t => t.Id == id, Ct));

    public Task<Guid> CategoryIdAsync(string key) => QueryAsync(async db => (await db.Categories.SingleAsync(c => c.Key == key, Ct)).Id);

    public Task<List<TransactionTag>> TagsOfAsync(Guid transactionId) => QueryAsync(db => db.TransactionTags.AsNoTracking().Where(t => t.TransactionId == transactionId).ToListAsync(Ct));

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
