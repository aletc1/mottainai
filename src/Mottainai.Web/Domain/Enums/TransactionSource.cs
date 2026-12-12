namespace Mottainai.Web.Domain.Enums;

/// <summary>Where a transaction came from.</summary>
public enum TransactionSource
{
    EnableBanking,
    FileImport,
    Manual,
}
