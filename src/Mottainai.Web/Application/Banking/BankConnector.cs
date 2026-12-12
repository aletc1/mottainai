namespace Mottainai.Web.Application.Banking;

/// <summary>
/// The Enable Banking application a call is made as. <paramref name="ApplicationId"/> is the <c>kid</c> of the JWT; <paramref name="KeyReference"/> names
/// the signing key (the Key Vault certificate name in Azure, the local application name for a PEM file in development).
/// </summary>
public sealed record BankConnector(string ApplicationId, string KeyReference);
