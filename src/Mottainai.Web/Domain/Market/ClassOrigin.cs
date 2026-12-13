namespace Mottainai.Web.Domain.Market;

/// <summary>Where an instrument's asset class came from. A manual class is never overwritten by a catalogue import.</summary>
public enum ClassOrigin
{
    Rule,
    Seed,
    Manual,
}
