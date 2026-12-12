namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>What a merge did: the change set that holds the moved movements (null when there were none), how many movements moved, how many child nodes moved under the target and how many rules were pointed at it.</summary>
public sealed record MergeResultDto(Guid? ChangeSetId, int Movements, int Children, int Rules);
