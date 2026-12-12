using Microsoft.Extensions.Options;
using Mottainai.Web.Application.OAuth;

namespace Mottainai.Web.Infrastructure.OAuth;

public sealed class McpSettings(IOptions<McpOptions> options, McpUrls urls) : IMcpSettings
{
    public bool Enabled => options.Value.Enabled;

    public string Issuer => urls.Issuer;
}
