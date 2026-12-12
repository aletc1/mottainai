namespace Mottainai.Web.Application.Banking;

/// <summary>A bank a connector can reach. <paramref name="MaximumConsentValidity"/> bounds the <c>valid_until</c> of an authorisation; <paramref name="LogoUrl"/> is an HTTPS address when the provider gives one.</summary>
public sealed record AspspInfo(
    AspspRef Ref,
    TimeSpan? MaximumConsentValidity,
    IReadOnlyList<string> PsuTypes,
    IReadOnlyList<string> RequiredPsuHeaders,
    string? LogoUrl = null);
