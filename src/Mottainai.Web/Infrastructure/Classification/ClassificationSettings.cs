using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Infrastructure.Classification;

public sealed class ClassificationSettings(IOptions<ClassificationOptions> options) : IClassificationSettings
{
    public TimeSpan DraftLifetime => options.Value.DraftLifetime > TimeSpan.Zero ? options.Value.DraftLifetime : TimeSpan.FromMinutes(15);

    public int MaxItems(ChangeOrigin origin) =>
        origin switch
        {
            ChangeOrigin.Mcp => Math.Max(1, options.Value.MaxItemsMcp),
            ChangeOrigin.Ui => Math.Max(1, options.Value.MaxItemsUi),
            _ => int.MaxValue,
        };
}
