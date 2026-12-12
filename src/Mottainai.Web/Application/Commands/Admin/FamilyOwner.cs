namespace Mottainai.Web.Application.Commands.Admin;

/// <summary>Who becomes the Owner of a new family: the administrator who creates it, or a person who accepts an invitation.</summary>
public enum FamilyOwner
{
    Me,
    Invite,
}
