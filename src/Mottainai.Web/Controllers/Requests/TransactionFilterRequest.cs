using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers.Requests;

public sealed record TransactionFilterRequest(
    string? Text,
    DateOnly? From,
    DateOnly? To,
    Guid? AccountId,
    Guid? HolderId,
    Guid? CategoryId,
    bool Uncategorised,
    Guid? TagId,
    decimal? MinAmount,
    decimal? MaxAmount,
    string? Sign,
    string? MovementType,
    string? Status,
    bool MissingFromSource = false,
    bool Joint = false,
    string? Nature = null)
{
    /// <summary>Null when the movement type or the status is not a name of its enum.</summary>
    public TransactionFilter? ToFilter()
    {
        MovementType? type = null;
        TransactionStatus? status = null;
        if (!string.IsNullOrWhiteSpace(MovementType) && !(Enum.TryParse(MovementType, ignoreCase: true, out MovementType t) && Enum.IsDefined(t)))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(MovementType))
        {
            type = Enum.Parse<MovementType>(MovementType, ignoreCase: true);
        }

        if (!string.IsNullOrWhiteSpace(Status))
        {
            if (!Enum.TryParse<TransactionStatus>(Status, ignoreCase: true, out var s) || !Enum.IsDefined(s))
            {
                return null;
            }

            status = s;
        }

        if (!NatureFilters.TryParse(Nature, out var nature))
        {
            return null;
        }

        return new TransactionFilter(Text, From, To, AccountId, HolderId, CategoryId, Uncategorised, TagId, MinAmount, MaxAmount, Sign, type, status, MissingFromSource) { JointOnly = Joint, Nature = nature };
    }
}
