using Mottainai.SpikeTools;

namespace Mottainai.UnitTests.SpikeTools;

public class PseudonymiserTests
{
    private readonly Pseudonymiser _pseudo = new("salt-one");

    [Fact]
    public void Map_IsDeterministicAndDependsOnTheSalt()
    {
        _pseudo.Map("abc123").ShouldBe(_pseudo.Map("abc123"));
        _pseudo.Map("abc123").ShouldNotBe(new Pseudonymiser("salt-two").Map("abc123"));
        _pseudo.Map("abc123").ShouldNotBe("abc123");
    }

    [Fact]
    public void Map_KeepsTheShapeOfEachKindOfIdentifier()
    {
        var uuid = _pseudo.Map("11111111-2222-3333-4444-555555555555");
        Guid.TryParse(uuid, out _).ShouldBeTrue();
        uuid.ShouldNotBe("11111111-2222-3333-4444-555555555555");

        var digits = _pseudo.Map("987654321");
        digits.Length.ShouldBe(9);
        digits.ShouldAllBe(c => char.IsAsciiDigit(c));

        var hex = _pseudo.Map("deadbeefcafe0123");
        hex.Length.ShouldBe(16);
        hex.ShouldAllBe(c => char.IsAsciiHexDigit(c));

        var mixed = _pseudo.Map("REF-AB12/CD");
        mixed.Length.ShouldBe(11);
        mixed[3].ShouldBe('-');
        mixed[8].ShouldBe('/');
        mixed.ShouldNotBe("REF-AB12/CD");
    }

    [Fact]
    public void Map_OfDigitsNeverLooksLikeASpanishPhone()
    {
        for (var i = 0; i < 200; i++)
        {
            _pseudo.Map((600000000 + i).ToString(System.Globalization.CultureInfo.InvariantCulture))[0].ShouldBeInRange('1', '5');
        }
    }

    [Fact]
    public void Map_OfLongDigitStringsNeverPassesLuhn()
    {
        for (var i = 0; i < 300; i++)
        {
            Luhn.IsValid(_pseudo.Map($"45391488034364{i:0000}"[..16])).ShouldBeFalse();
        }
    }

    [Fact]
    public void MapDigitRun_KeepsSeparatorsAndMasksAndStartsWithZero()
    {
        var mapped = _pseudo.MapDigitRun("4539 1488 0343 6467");

        mapped.Length.ShouldBe(19);
        mapped[4].ShouldBe(' ');
        mapped[0].ShouldBe('0');
        _pseudo.MapDigitRun("5489********1234")[4..12].ShouldBe("********");
    }

    [Fact]
    public void MakeFake_ProducesValidIbansOfTheSameLength()
    {
        foreach (var (country, length) in new[] { ("ES", 24), ("DE", 22), ("GB", 22), ("LT", 20) })
        {
            var fake = Iban.MakeFake(country, length, 12345);

            fake.Length.ShouldBe(length);
            Iban.IsValid(fake).ShouldBeTrue();
            Iban.IsFake(fake).ShouldBeTrue();
        }
    }
}
