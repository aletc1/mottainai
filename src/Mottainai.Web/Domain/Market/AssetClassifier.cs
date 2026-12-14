using System.Globalization;
using System.Text;

namespace Mottainai.Web.Domain.Market;

/// <summary>
/// The one place that turns a catalogue's raw type into an <see cref="AssetClass"/>. Trade Republic's vocabulary (Acción, ETF, Cripto, Subyacente, Cuenta) and Xetra's (CS, ETF, ETC, ETN) are
/// both understood. "Subyacente" is split into commodity and index by the ISIN prefix (<c>XC</c>) and the sector text; anything that matches nothing is <see cref="AssetClass.Other"/> with an
/// issue code, never a guess. A class from the curated seed wins over every rule. Each rule has a unit test.
/// </summary>
public static class AssetClassifier
{
    public const string UnknownRawType = "unknown-raw-type";
    public const string UnknownUnderlying = "unknown-underlying";

    public static AssetClassification Classify(CatalogueFacts facts)
    {
        if (facts.SeedClass is { } seeded)
        {
            return new AssetClassification(seeded, ClassOrigin.Seed, null, null);
        }

        return Normalise(facts.RawType) switch
        {
            "accion" or "stock" or "cs" or "common stock" or "aktie" => Rule(AssetClass.Stock),
            "etf" => Rule(AssetClass.Etp, EtpKind.Etf),
            // OpenFIGI's "ETP" covers funds, commodities and notes alike: an ETP whose kind nobody stated has none.
            "etp" => Rule(AssetClass.Etp),
            "etc" => Rule(AssetClass.Etp, EtpKind.Etc),
            "etn" => Rule(AssetClass.Etp, EtpKind.Etn),
            "cripto" or "crypto" or "kryptowaehrung" => Rule(AssetClass.Crypto),
            "cuenta" or "cash" => Rule(AssetClass.Cash),
            "subyacente" or "underlying" => Underlying(facts),
            _ => new AssetClassification(AssetClass.Other, ClassOrigin.Rule, null, UnknownRawType),
        };
    }

    private static AssetClassification Underlying(CatalogueFacts facts)
    {
        if (facts.Isin?.StartsWith("XC", StringComparison.OrdinalIgnoreCase) == true)
        {
            return Rule(AssetClass.Commodity);
        }

        var sector = Normalise(facts.SectorText ?? string.Empty);
        if (sector.Contains("materias primas", StringComparison.Ordinal) || sector.Contains("commodit", StringComparison.Ordinal))
        {
            return Rule(AssetClass.Commodity);
        }

        if (sector.Contains("indice", StringComparison.Ordinal) || sector.Contains("index", StringComparison.Ordinal))
        {
            return Rule(AssetClass.Index);
        }

        return new AssetClassification(AssetClass.Other, ClassOrigin.Rule, null, UnknownUnderlying);
    }

    private static AssetClassification Rule(AssetClass assetClass, EtpKind? kind = null) => new(assetClass, ClassOrigin.Rule, kind, null);

    private static string Normalise(string text)
    {
        var decomposed = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
        {
            builder.Append(c);
        }

        return builder.ToString();
    }
}
