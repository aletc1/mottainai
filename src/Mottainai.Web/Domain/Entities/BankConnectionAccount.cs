namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// An account that a bank session grants, with its session-scoped uid. One real account is one <see cref="BankAccount"/> whoever connected it, so when two members
/// connect the same one (a joint account) it has a link row per connection but is imported only through the connection in
/// <c>BankAccount.BankConnectionId</c>. The rows also count the capacity a connector has used.
/// </summary>
public sealed class BankConnectionAccount : ITenantScoped
{
    public Guid TenantId { get; set; }

    public Guid BankConnectionId { get; init; }

    public Guid BankAccountId { get; init; }

    /// <summary>Valid only while this session is authorised; a reconnection rewrites it.</summary>
    public required string EbAccountUid { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
