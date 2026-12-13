namespace Mottainai.Web.Domain.Market;

/// <summary><c>IssueCode</c> is set when the class is <see cref="AssetClass.Other"/> because nothing matched: it shows up in /admin as a classification issue and is never guessed.</summary>
public sealed record AssetClassification(AssetClass AssetClass, ClassOrigin Origin, EtpKind? EtpKind, string? IssueCode);
