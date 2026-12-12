using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.OAuth;

/// <summary>The person approves. <paramref name="Scopes"/> are the ones they left ticked; read is always granted and the family is the one of their session.</summary>
public sealed record ApproveConsent(string Request, IReadOnlyList<string> Scopes) : IRequest<ApproveConsent, ValueTask<Result<ApprovedConsent>>>;
