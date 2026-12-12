using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Account;

public sealed record UnlinkProvider(string Provider) : IRequest<UnlinkProvider, ValueTask<Result>>;
