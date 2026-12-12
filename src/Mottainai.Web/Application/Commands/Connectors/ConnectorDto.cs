namespace Mottainai.Web.Application.Commands.Connectors;

/// <summary>What everyone in the family sees of a connector. The application id and the key name are not shown: they identify the connector to the bank.</summary>
public sealed record ConnectorDto(
    Guid Id,
    string Name,
    Guid OwnerUserId,
    string? OwnerName,
    string Status,
    int AccountCapacity,
    int AccountsUsed,
    int ConnectionCount,
    bool HasKey,
    bool IsMine,
    bool CanDelete,
    DateTimeOffset CreatedAt)
{
    public int AccountsFree => Math.Max(0, AccountCapacity - AccountsUsed);
}
