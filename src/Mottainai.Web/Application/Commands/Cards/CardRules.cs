using Mottainai.Web.Application.Cards;

namespace Mottainai.Web.Application.Commands.Cards;

public static class CardRules
{
    public const int MaxName = 200;
    public const int MinText = 3;
    public const int MaxText = 100;

    public static bool ValidName(string? name) => name?.Trim() is { Length: > 0 and <= MaxName };

    public static bool ValidText(string? text) => text?.Trim() is { Length: >= MinText and <= MaxText };

    public static CardChargeDto ToDto(CycleCheck check) => new(check.Date, check.Charged, check.Purchases, check.Status.ToString(), check.From, check.To);
}
