using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The names of the instruments in a list, to put a key and a name on a movement.</summary>
internal static class FocusRows
{
    public static FocusMovementDto Movement(FocusMovement m, IReadOnlyDictionary<Guid, (string Key, string Name)> names) =>
        new(names[m.InstrumentId].Key, names[m.InstrumentId].Name, m.Change.ToString(), m.PreviousRank, m.NewRank, m.NewStage, m.Reason.ToString(), m.Detail);
}
