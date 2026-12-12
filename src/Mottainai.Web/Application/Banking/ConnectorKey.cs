namespace Mottainai.Web.Application.Banking;

/// <summary>A connector's signing key. <paramref name="KeyName"/> is stored on <c>eb_applications</c>; the public certificate is what is imported into Enable Banking.</summary>
public sealed record ConnectorKey(string KeyName, string PublicCertificatePem);
