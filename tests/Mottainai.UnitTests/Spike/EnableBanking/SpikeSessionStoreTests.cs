using Microsoft.Extensions.Options;
using Mottainai.Web.Spike.EnableBanking;

namespace Mottainai.UnitTests.Spike.EnableBanking;

public sealed class SpikeSessionStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"mottainai-spike-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Theory]
    [InlineData("Mock ASPSP", "Mock_ASPSP")]
    [InlineData("../../etc", ".._.._etc")]
    [InlineData("Caixa/Bank\\x", "Caixa_Bank_x")]
    public void ToFolderName_ReplacesUnsafeCharacters(string name, string expected)
    {
        SpikeSessionStore.ToFolderName(name).ShouldBe(expected);
    }

    [Fact]
    public async Task SaveAsync_ThenList_ReturnsTheSessionWithItsAccounts()
    {
        var store = new SpikeSessionStore(Options.Create(new SpikeOptions { DataPath = _root }));
        var json = """{"session_id":"s-1","accounts":[{"uid":"u-1"},{"uid":"u-2"}]}"""u8.ToArray();

        var directory = await store.SaveAsync("alex-1", "Mock ASPSP", json, TestContext.Current.CancellationToken);

        Path.GetRelativePath(_root, directory).ShouldStartWith(Path.Combine("alex-1", "Mock_ASPSP"));
        var entry = store.List().ShouldHaveSingleItem();
        entry.App.ShouldBe("alex-1");
        entry.Aspsp.ShouldBe("Mock_ASPSP");
        entry.SessionId.ShouldBe("s-1");
        entry.AccountUids.ShouldBe(["u-1", "u-2"]);
    }

    [Fact]
    public void List_WhenNothingWasSaved_IsEmpty()
    {
        new SpikeSessionStore(Options.Create(new SpikeOptions { DataPath = _root })).List().ShouldBeEmpty();
    }
}
