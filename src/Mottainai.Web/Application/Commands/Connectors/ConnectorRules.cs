using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Connectors;

internal static class ConnectorRules
{
    public const int MaxNameLength = 200;
    public const int MaxCapacity = 100;

    public static bool IsValidCapacity(int capacity) => capacity is >= 1 and <= MaxCapacity;

    /// <summary>Only the person who created a connector holds its key and can set it up; the family Owner can delete it, not operate it.</summary>
    public static bool IsOperatedBy(EbApplication connector, Guid? userId) => userId is { } id && connector.OwnerUserId == id;

    /// <summary>Enable Banking application ids are UUIDs; anything else is a typo, so it is refused before it is sent anywhere.</summary>
    public static bool IsPlausibleApplicationId(string value) =>
        value.Length is >= 8 and <= 100 && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
