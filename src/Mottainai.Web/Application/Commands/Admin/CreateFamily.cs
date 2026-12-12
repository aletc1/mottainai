using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin;

public sealed record CreateFamily(string Name, FamilyOwner Owner) : IRequest<CreateFamily, ValueTask<Result<CreatedFamilyDto>>>;
