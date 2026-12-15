namespace Mottainai.Web.Application.Market.Official;

/// <summary>One row of the SEC's list of tickers on an exchange: the ten-digit CIK, the name, the ticker as the SEC writes it and the exchange.</summary>
public sealed record SecTicker(string Cik, string Name, string Ticker, string? Exchange);
