using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Accounts;

namespace Mottainai.Web.Infrastructure.Authentication;

public sealed class AuthSettings(IOptions<AuthOptions> options) : IAuthSettings
{
    public IReadOnlyList<string> PlatformAdminEmails => options.Value.PlatformAdminEmails;
}
