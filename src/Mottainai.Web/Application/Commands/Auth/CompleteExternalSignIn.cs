using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;

namespace Mottainai.Web.Application.Commands.Auth;

/// <summary>Called when a provider has answered and its id_token is validated: decides whether this identity may sign in, accepts an invitation or links a provider.</summary>
public sealed record CompleteExternalSignIn(ExternalIdentity Identity, SignInIntent Intent)
    : IRequest<CompleteExternalSignIn, ValueTask<SignInResult>>;
