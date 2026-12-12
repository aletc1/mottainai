using Mottainai.Web.Application.Commands.Admin;

namespace Mottainai.Web.Controllers.Requests;

public sealed record CreateFamilyRequest(string? Name, FamilyOwner Owner);
