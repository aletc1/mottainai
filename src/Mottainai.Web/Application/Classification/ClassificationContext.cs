using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Classification;

/// <summary>What the conditions and the engine need to know about the family besides the movement: its own IBAN hashes, who holds each account, the MCC map and which nodes are usable.</summary>
public sealed class ClassificationContext
{
    public IReadOnlySet<IbanHash> OwnAccountHashes { get; init; } = new HashSet<IbanHash>();

    public IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> HoldersByAccount { get; init; } = new Dictionary<Guid, IReadOnlySet<Guid>>();

    public MccResolver Mcc { get; init; } = MccResolver.Empty;

    /// <summary>The family's active <c>internal_transfer</c> node, where paired transfer legs go; null when it is archived or missing (then nothing is paired).</summary>
    public Guid? InternalTransferCategoryId { get; init; }

    /// <summary>The kind of every category (active or not), to tell a transfer, a saving or a refund from an ordinary category.</summary>
    public IReadOnlyDictionary<Guid, CategoryKind> CategoryKinds { get; init; } = new Dictionary<Guid, CategoryKind>();

    /// <summary>Archived categories and tags are not offered to rules: an action that points at one does nothing.</summary>
    public IReadOnlySet<Guid> ActiveCategories { get; init; } = new HashSet<Guid>();

    public IReadOnlySet<Guid> ActiveTags { get; init; } = new HashSet<Guid>();
}
