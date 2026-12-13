using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// A family's written analysis of a market instrument, saved by its Claude over MCP (INV-2, docs/decisions/0018). Family data that points at global reference data:
/// the instrument is referenced by id only (ADR 0017), and nothing here is ever shared between families. Each save is a new <see cref="Version"/>; a delete is soft
/// (<see cref="DeletedAt"/>) and version numbers are never reused. <c>Sections</c> and <c>Context</c> are JSON documents: the text Claude wrote, and what the app knew when
/// it was saved (the app's own stamp, never supplied by the client).
/// </summary>
public sealed class InstrumentAnalysis : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid InstrumentId { get; set; }

    public int Version { get; set; }

    public int SchemaVersion { get; set; }

    public required string Language { get; set; }

    public required string Sections { get; set; }

    public required string Context { get; set; }

    /// <summary>The asset class when it was saved: a change of class makes the analysis out of date.</summary>
    public AssetClass AssetClass { get; set; }

    /// <summary>No foreign key on purpose, like the audit log: the analysis survives a removed member.</summary>
    public Guid? SavedByUserId { get; set; }

    /// <summary>The host or id of the MCP client that saved it.</summary>
    public string? McpClient { get; set; }

    public ChangeOrigin Origin { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    public Guid? DeletedByUserId { get; set; }
}
