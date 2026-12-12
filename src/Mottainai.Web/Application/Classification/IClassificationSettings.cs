using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>What change sets need from the <c>Classification</c> configuration (docs/classification.md). Values come from configuration, never from a request.</summary>
public interface IClassificationSettings
{
    /// <summary>How long a draft can be applied after it is proposed.</summary>
    TimeSpan DraftLifetime { get; }

    /// <summary>The most movements a change set may change, by who proposes it. The system (the post-sync hook) has no limit: it only classifies what a sync brought.</summary>
    int MaxItems(ChangeOrigin origin);
}
