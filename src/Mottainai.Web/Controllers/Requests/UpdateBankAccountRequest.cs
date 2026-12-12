using Mottainai.Web.Application.Commands.BankAccounts;

namespace Mottainai.Web.Controllers.Requests;

public sealed record UpdateBankAccountRequest(string? Alias, string Kind, bool IsActive, IReadOnlyList<HolderShare> Holders);
