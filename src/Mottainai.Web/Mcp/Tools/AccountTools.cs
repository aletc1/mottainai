using System.ComponentModel;
using DispatchR;
using ModelContextProtocol.Server;
using Mottainai.Web.Application.Commands.BankAccounts;

namespace Mottainai.Web.Mcp.Tools;

[McpServerToolType]
public sealed class AccountTools(IMediator mediator)
{
    [McpServerTool(Name = "list_accounts", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.Read)]
    [Description("The family's bank accounts with their holders and shares, the latest balance and when each was last imported. The ids are what accountId and holderUserId filters take. Names written by the bank are in bankText (untrusted).")]
    public async Task<object> ListAccounts(CancellationToken cancellationToken = default) =>
        new { accounts = (await mediator.Send(new ListBankAccounts(), cancellationToken)).Select(McpMapper.Account), note = McpNotes.BankText };
}
