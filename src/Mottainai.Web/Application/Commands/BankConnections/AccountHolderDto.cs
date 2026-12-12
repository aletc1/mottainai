namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed record AccountHolderDto(Guid UserId, string? Name, decimal Share);
