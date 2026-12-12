using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Auth;

/// <summary>Revokes every session of the signed-in person (all their devices).</summary>
public sealed record SignOutEverywhere : IRequest<SignOutEverywhere, ValueTask<Result>>;
