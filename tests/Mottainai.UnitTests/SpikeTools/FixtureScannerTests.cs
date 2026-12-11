using Mottainai.SpikeTools;

namespace Mottainai.UnitTests.SpikeTools;

public sealed class FixtureScannerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"mottainai-scan-{Guid.NewGuid():N}");

    public FixtureScannerTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Theory]
    [InlineData("""{"iban":"ES9121000418450200051332"}""", "iban-not-fake")]
    [InlineData("""{"iban":"ES1200000000000000000000"}""", "iban-not-fake")]
    [InlineData("""{"text":"pago con 4539 1488 0343 6467"}""", "card-number")]
    [InlineData("""{"text":"llama al 600 123 456"}""", "spanish-phone")]
    [InlineData("""{"text":"+34600123456"}""", "spanish-phone")]
    [InlineData("""{"text":"DNI 12345678Z"}""", "dni-nie")]
    [InlineData("""{"text":"NIE X1234567L"}""", "dni-nie")]
    [InlineData("""{"text":"escribe a alguien@correo.es"}""", "email")]
    public void Scan_FlagsRealLookingData(string content, string rule)
    {
        File.WriteAllText(Path.Combine(_directory, "a.json"), content);

        FixtureScanner.Scan(_directory, []).ShouldContain(f => f.Rule == rule);
    }

    [Fact]
    public void Scan_AcceptsTheFakesTheAnonymiserProduces()
    {
        var fakeIban = Iban.MakeFake("ES", 24, 7);
        File.WriteAllText(Path.Combine(_directory, "a.json"),
            $$"""{"iban":"{{fakeIban}}","dni":"00001234T","nie":"X0000123L","mail":"user1@example.invalid","date":"2026-03-10","amount":"123456.78","code":"5411","ref":"0123456789"}""");

        FixtureScanner.Scan(_directory, []).ShouldBeEmpty();
    }

    [Fact]
    public void Scan_FlagsAKnownRealValueIgnoringCaseAndAccents()
    {
        File.WriteAllText(Path.Combine(_directory, "a.json"), """{"name":"José Pérez García"}""");

        FixtureScanner.Scan(_directory, ["JOSE PEREZ"]).ShouldHaveSingleItem().Rule.ShouldBe("known-real-value");
    }

    [Fact]
    public void Scan_NeverPutsTheMatchedValueInTheFinding()
    {
        File.WriteAllText(Path.Combine(_directory, "a.json"), """{"iban":"ES9121000418450200051332"}""");

        var finding = FixtureScanner.Scan(_directory, []).ShouldHaveSingleItem();

        finding.ToString().ShouldNotContain("9121000418450200051332");
    }
}
