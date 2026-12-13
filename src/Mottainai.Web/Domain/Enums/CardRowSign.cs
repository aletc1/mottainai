namespace Mottainai.Web.Domain.Enums;

/// <summary>Which movements of a dashboard card row count: all of them as a signed net, only money out, or only money in.</summary>
public enum CardRowSign
{
    Net,
    Debit,
    Credit,
}
