using System.Text.Json;
using Mottainai.Web.Application.Market;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// The 50 hand labels of INV-3 (spike-fundamentals.md section 11: names and labels as published there). The file <c>.market-data/labels.json</c> did not survive, so
/// <c>probe-fundamentals labels</c> writes it again, with the ISINs written down here from memory and then checked locally (check digit, and the name OpenFIGI gives the ISIN).
/// Nothing about it is committed beyond this table of public identifiers and the labels the report already lists.
/// </summary>
internal static class LabelFile
{
    private static readonly (string Name, string Isin, string? Ticker, string Region, string Sector, string Industry)[] Table =
    [
        ("Apple", "US0378331005", "AAPL", "US", "technology", "hardware_equipment"),
        ("Microsoft", "US5949181045", "MSFT", "US", "technology", "software"),
        ("NVIDIA", "US67066G1040", "NVDA", "US", "technology", "semiconductors"),
        ("Amazon", "US0231351067", "AMZN", "US", "consumer_discretionary", "retail_internet"),
        ("Alphabet", "US02079K3059", "GOOGL", "US", "communication", "interactive_media"),
        ("Meta Platforms", "US30303M1027", "META", "US", "communication", "interactive_media"),
        ("Tesla", "US88160R1014", "TSLA", "US", "consumer_discretionary", "automobiles"),
        ("JPMorgan Chase", "US46625H1005", "JPM", "US", "financials", "banks"),
        ("Visa", "US92826C8394", "V", "US", "financials", "consumer_finance"),
        ("Johnson & Johnson", "US4781601046", "JNJ", "US", "health", "pharmaceuticals"),
        ("Eli Lilly", "US5324571083", "LLY", "US", "health", "pharmaceuticals"),
        ("Exxon Mobil", "US30231G1022", "XOM", "US", "energy", "oil_gas_integrated"),
        ("Coca-Cola", "US1912161007", "KO", "US", "consumer_staples", "beverages"),
        ("Procter & Gamble", "US7427181091", "PG", "US", "consumer_staples", "household_personal_products"),
        ("Walmart", "US9311421039", "WMT", "US", "consumer_staples", "food_staples_retail"),
        ("Home Depot", "US4370761029", "HD", "US", "consumer_discretionary", "retail_specialty"),
        ("Boeing", "US0970231058", "BA", "US", "industrials", "aerospace_defense"),
        ("Caterpillar", "US1491231015", "CAT", "US", "industrials", "machinery"),
        ("Verizon", "US92343V1044", "VZ", "US", "communication", "telecom"),
        ("Netflix", "US64110L1061", "NFLX", "US", "communication", "media_entertainment"),
        ("NextEra Energy", "US65339F1012", "NEE", "US", "utilities", "electric_utilities"),
        ("Newmont", "US6516391066", "NEM", "US", "materials", "metals_mining"),
        ("Union Pacific", "US9078181081", "UNP", "US", "industrials", "transport_shipping"),
        ("Prologis", "US74340W1036", "PLD", "US", "real_estate", "reits"),
        ("McDonald's", "US5801351017", "MCD", "US", "consumer_discretionary", "hotels_restaurants_leisure"),
        ("Iberdrola", "ES0144580Y14", null, "EU", "utilities", "electric_utilities"),
        ("Inditex", "ES0148396007", null, "EU", "consumer_discretionary", "retail_specialty"),
        ("Banco Santander", "ES0113900J37", null, "EU", "financials", "banks"),
        ("Telefonica", "ES0178430E18", null, "EU", "communication", "telecom"),
        ("Repsol", "ES0173516115", null, "EU", "energy", "oil_gas_integrated"),
        ("Amadeus IT Group", "ES0109067019", null, "EU", "technology", "it_services"),
        ("Ferrovial", "NL0015001FS8", null, "EU", "industrials", "construction_engineering"),
        ("Cellnex", "ES0105066007", null, "EU", "communication", "telecom"),
        ("SAP", "DE0007164600", null, "EU", "technology", "software"),
        ("Siemens", "DE0007236101", null, "EU", "industrials", "conglomerates"),
        ("Allianz", "DE0008404005", null, "EU", "financials", "insurance"),
        ("Mercedes-Benz Group", "DE0007100000", null, "EU", "consumer_discretionary", "automobiles"),
        ("Deutsche Telekom", "DE0005557508", null, "EU", "communication", "telecom"),
        ("BASF", "DE000BASF111", null, "EU", "materials", "chemicals"),
        ("Bayer", "DE000BAY0017", null, "EU", "health", "pharmaceuticals"),
        ("ASML", "NL0010273215", null, "EU", "technology", "semiconductor_equipment"),
        ("LVMH", "FR0000121014", null, "EU", "consumer_discretionary", "apparel_luxury"),
        ("TotalEnergies", "FR0000120271", null, "EU", "energy", "oil_gas_integrated"),
        ("Sanofi", "FR0000120578", null, "EU", "health", "pharmaceuticals"),
        ("Air Liquide", "FR0000120073", null, "EU", "materials", "chemicals"),
        ("Airbus", "NL0000235190", null, "EU", "industrials", "aerospace_defense"),
        ("Nestle", "CH0038863350", null, "EU", "consumer_staples", "food_products"),
        ("Novartis", "CH0012005267", null, "EU", "health", "pharmaceuticals"),
        ("Unilever", "GB00B10RZP78", null, "EU", "consumer_staples", "household_personal_products"),
        ("Anheuser-Busch InBev", "BE0974293251", null, "EU", "consumer_staples", "beverages"),
    ];

    public static string Path() => System.IO.Path.Combine(ToolHost.DataFolder(), "labels.json");

    public static List<LabelledCompany> Read() =>
        File.Exists(Path()) ? JsonSerializer.Deserialize<List<LabelledCompany>>(File.ReadAllText(Path()), Drafts.Json) ?? [] : [];

    public static async Task<int> WriteAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        const string basis = "hand label from the company's own public business description (INV-3, spike-fundamentals.md section 11)";
        var labels = Table.Select(t => new LabelledCompany(t.Name, t.Isin, t.Ticker, t.Region, t.Sector, t.Industry, basis)).ToList();
        var badDigit = labels.Where(l => !Isin.IsValid(l.Isin)).Select(l => l.Name).ToList();
        Console.WriteLine($"{labels.Count} labels; ISINs failing the check digit: {(badDigit.Count == 0 ? "none" : string.Join(", ", badDigit))}");

        // The name OpenFIGI gives each ISIN is the second check (a mistyped ISIN with a valid check digit would be another company).
        var figi = new FigiCache();
        await figi.ResolveAsync(services, labels.Select(l => l.Isin), cancellationToken);
        foreach (var label in labels)
        {
            var name = figi.Of(label.Isin).Select(l => l.Name).FirstOrDefault(n => n is not null);
            var first = label.Name.Split(' ', '-', '.')[0];
            if (name is null || !name.Contains(first, StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine($"  CHECK {label.Name} {label.Isin}: OpenFIGI says '{name ?? "(nothing)"}'");
            }
        }

        File.WriteAllText(Path(), JsonSerializer.Serialize(labels, Drafts.Json));
        Console.WriteLine($"written {Path()} (git-ignored)");

        return 0;
    }
}
