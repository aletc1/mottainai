namespace Mottainai.Web.Domain.Enums;

/// <summary>Who put a tag on a transaction. A person's tags are never removed by a rule.</summary>
public enum TagSource
{
    Manual,
    Rule,
    System,
}
