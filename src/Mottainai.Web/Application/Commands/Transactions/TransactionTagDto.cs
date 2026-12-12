namespace Mottainai.Web.Application.Commands.Transactions;

/// <summary>A tag on a movement: its id, the full path of the tag and who put it there (<c>Manual</c>, <c>Rule</c> or <c>System</c>).</summary>
public sealed record TransactionTagDto(Guid Id, string Path, string Source);
