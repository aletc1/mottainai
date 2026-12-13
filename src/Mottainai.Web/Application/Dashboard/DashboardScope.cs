namespace Mottainai.Web.Application.Dashboard;

/// <summary>What a dashboard view is about: a period and who. A holder's amounts are their share of each account; <paramref name="JointOnly"/> keeps the accounts that have more than one holder, in full.</summary>
public sealed record DashboardScope(DateOnly? From, DateOnly? To, Guid? HolderUserId, bool JointOnly);
