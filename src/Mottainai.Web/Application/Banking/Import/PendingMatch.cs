using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Banking.Import;

/// <summary>A pending movement and the booked one that replaced it, with the rule that matched them (docs/decisions/0008-pending-booked-reconciliation.md).</summary>
public sealed record PendingMatch(Transaction Pending, Transaction Booked, string Rule, int DayDelta);
