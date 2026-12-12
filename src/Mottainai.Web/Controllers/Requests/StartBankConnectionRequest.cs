namespace Mottainai.Web.Controllers.Requests;

public sealed record StartBankConnectionRequest(Guid ConnectorId, string AspspName, string Country, string PsuType);
