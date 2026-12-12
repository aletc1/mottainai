using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Auth;

public sealed record GetCurrentSession : IRequest<GetCurrentSession, ValueTask<Result<SessionDto>>>;
