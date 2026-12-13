using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.OAuth;

/// <summary>The person declines: the client is sent back to its registered redirect with <c>access_denied</c>.</summary>
public sealed record DenyConsent(string Request) : IRequest<DenyConsent, ValueTask<Result<DeniedConsent>>>;
