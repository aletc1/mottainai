namespace Mottainai.Web.Domain.Enums;

/// <summary>Who set the category of a transaction.</summary>
public enum ClassificationSource
{
    Rule,
    Mcc,
    Manual,
    AI,

    /// <summary>A classification that predates the rules engine (S8): kept until a rule, the MCC map or a person replaces it.</summary>
    System,
}
