namespace Mottainai.Web.Application.Banking.Import;

/// <param name="AccountId">The account to import.</param>
/// <param name="Connector">Who signs the calls.</param>
/// <param name="Aspsp">The bank, for telemetry and bank-specific behaviour.</param>
/// <param name="Psu">The PSU headers still sent (shared with the rest of the run).</param>
/// <param name="RunId">The sync run this import belongs to, for the provenance of what classifies its movements.</param>
/// <param name="Initial">The first import after authorising: the deepest history the bank gives. Otherwise only what is new since the last booked movement.</param>
public sealed record AccountImportRequest(Guid AccountId, BankConnector Connector, AspspRef Aspsp, PsuState Psu, bool Initial, Guid? RunId = null);
