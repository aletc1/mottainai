using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>
/// The bank's redirect: the one-time authorisation <paramref name="Code"/>, the <paramref name="State"/> sent in <c>POST /auth</c> and, when the person cancelled or the bank failed,
/// <paramref name="Error"/>. The code and the state are secrets until used, so nothing prints them.
/// </summary>
public sealed record CompleteBankConnection(string? Code, string? State, string? Error) : IRequest<CompleteBankConnection, ValueTask<Result<CompletedConnectionDto>>>
{
    public override string ToString() => nameof(CompleteBankConnection);
}
