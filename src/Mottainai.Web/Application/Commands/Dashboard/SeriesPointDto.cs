namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>One month of the last-twelve-months chart. <paramref name="Partial"/> flags a month the history does not fully cover or that is still running.</summary>
public sealed record SeriesPointDto(string Month, decimal Income, decimal Spending, decimal Net, bool Partial);
