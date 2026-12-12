namespace Mottainai.Web.Domain.Enums;

/// <summary>Which of the two trees an operation works on. They share their structure; a transaction has one category and any number of tags.</summary>
public enum TreeKind
{
    Category,
    Tag,
}
