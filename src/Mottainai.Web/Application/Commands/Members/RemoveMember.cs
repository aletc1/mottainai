using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Members;

public sealed record RemoveMember(Guid UserId) : IRequest<RemoveMember, ValueTask<Result>>;
