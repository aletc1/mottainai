using System.IO.Compression;
using System.Runtime.CompilerServices;
using Mottainai.Web.Application.Cards;
using Mottainai.Web.Infrastructure.Cards;

namespace Mottainai.UnitTests.Infrastructure.Cards;

/// <summary>The legacy .xls the banks export, read and parsed. The fixtures are invented.</summary>
public class ExcelCardStatementReaderTests
{
    private static byte[] Fixture(string name, [CallerFilePath] string here = "") =>
        File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "fixtures", "cards", name));

    [Fact]
    public void ACaixaStatement_IsReadSigned_WithIdenticalRowsKept()
    {
        var sheet = new ExcelCardStatementReader().Read(Fixture("caixa-card.xls"), 100);

        var rows = CaixaBankStatementParser.Parse(sheet!).Value!;

        rows.Select(r => r.Amount).ShouldBe([10.5m, -120.19m, -120.19m, -4m]);
        rows[0].Concept.ShouldBe("TIENDA INVENTADA Ñ");
        rows[0].Date.ShouldBe(new DateOnly(2026, 2, 28));
    }

    [Fact]
    public void ADebitCardExport_IsRefused()
    {
        var sheet = new ExcelCardStatementReader().Read(Fixture("debit-card.xls"), 100);

        CaixaBankStatementParser.Parse(sheet!).Code.ShouldBe("debit-card-file");
    }

    [Fact]
    public void AZipThatExpandsTooMuch_IsNotRead()
    {
        using var bytes = new MemoryStream();
        using (var archive = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entry = archive.CreateEntry("xl/sharedStrings.xml").Open();
            var block = new byte[1024 * 1024];
            for (var i = 0; i < 21; i++)
            {
                entry.Write(block);
            }
        }

        bytes.Length.ShouldBeLessThan(1024 * 1024); // it passes the upload limit
        new ExcelCardStatementReader().Read(bytes.ToArray(), 100).ShouldBeNull();
    }

    /// <summary>An encrypted .xlsx is not a zip from outside, so its size could not be checked: it is not opened at all.</summary>
    [Fact]
    public void AnEncryptedWorkbook_IsNotRead_EvenWithTheDefaultPassword() =>
        new ExcelCardStatementReader().Read(Fixture("encrypted-card.xlsx"), 100).ShouldBeNull();

    [Fact]
    public void ADamagedWorkbook_IsNotRead_AndThrowsNothing() =>
        new ExcelCardStatementReader().Read(Fixture("damaged-card.xlsx"), 100).ShouldBeNull();

    [Fact]
    public void ASheetWiderThanAStatement_IsNotRead() =>
        new ExcelCardStatementReader().Read(Fixture("wide-card.xlsx"), 100).ShouldBeNull();

    [Fact]
    public void WhatIsNotASpreadsheet_OrIsTooLong_IsNotRead()
    {
        var reader = new ExcelCardStatementReader();

        reader.Read("not a spreadsheet"u8.ToArray(), 100).ShouldBeNull();
        reader.Read([], 100).ShouldBeNull();
        reader.Read(Fixture("caixa-card.xls"), 2).ShouldBeNull();
    }
}
