namespace Mottainai.Web.Application.Banking;

/// <summary>Who makes a call (the connector), against which bank (for telemetry and bank-specific behaviour) and, when the user is present, on behalf of whom.</summary>
public sealed record BankCall(BankConnector Connector, AspspRef? Aspsp = null, PsuContext? Psu = null);
