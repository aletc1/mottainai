using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Connectors;

internal static class ConnectorMapping
{
    /// <summary>The owner's name is filled by the list; the commands answer for the person who made them, who knows their own name.</summary>
    public static ConnectorDto ToDto(EbApplication connector, ICurrentUser current, int accountsUsed, int connectionCount) =>
        new(
            connector.Id,
            connector.DisplayName,
            connector.OwnerUserId,
            OwnerName: null,
            connector.Status.ToString(),
            connector.AccountCapacity,
            accountsUsed,
            connectionCount,
            connector.KeyVaultKeyName is not null,
            connector.OwnerUserId == current.UserId,
            connector.OwnerUserId == current.UserId || current.IsOwner,
            connector.CreatedAt);
}
