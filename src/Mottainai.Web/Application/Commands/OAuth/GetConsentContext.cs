using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.OAuth;

/// <summary>What the consent screen shows for an authorisation request (a local <c>/oauth/authorize?...</c> URL).</summary>
public sealed record GetConsentContext(string Request) : IRequest<GetConsentContext, ValueTask<Result<ConsentContextDto>>>;
