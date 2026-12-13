namespace Mottainai.Web.Mcp;

/// <summary>
/// What a tool or prompt needs. <see cref="Read"/> needs <c>finance.read</c> and <see cref="Write"/> needs <c>finance.write</c> (the S9 finance tools);
/// <see cref="MarketRead"/> needs <c>market.read</c> and <see cref="InvestmentWrite"/> needs <c>investment.write</c> together with <c>market.read</c> (INV-2).
/// A tool only gets the scope it names: finance access never opens an investment tool, and the other way round.
/// </summary>
public enum McpAccess
{
    Read,
    Write,
    MarketRead,
    InvestmentWrite,
}
