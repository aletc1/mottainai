using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Commands.Connectors;
using Mottainai.Web.Application.Common;

namespace Mottainai.UnitTests.Application.Commands.Connectors;

public class ConnectorFailuresTests
{
    private static BankErrorDetails Vault(int status, string? code = null) => new("key.import", status, code);

    [Fact]
    public void AKeyVaultRefusalOfTheKey_IsAKeyProblem_NotABankOutage()
    {
        // The vault answered 400 BadParameter to an import: the person must not be told that Enable Banking is down.
        var result = ConnectorFailures.From<string>(new ProviderErrorException(Vault(400, "BadParameter"), "KEY_VAULT_ERROR"));

        result.Kind.ShouldBe(ErrorKind.Unavailable);
        result.Code.ShouldBe("key-unavailable");
    }

    [Fact]
    public void AKeyThatAlreadyExists_IsAConflict() =>
        ConnectorFailures.From<string>(new ProviderErrorException(Vault(409), "KEY_EXISTS")).Code.ShouldBe("key-exists");

    [Fact]
    public void ANoAnswerFromTheBank_StillSaysSo() =>
        ConnectorFailures.From<string>(new AspspUnavailableException(new BankErrorDetails("aspsps", 503))).Code.ShouldBe("bank-provider-unavailable");
}
