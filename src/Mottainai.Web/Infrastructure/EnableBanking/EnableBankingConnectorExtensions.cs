using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Infrastructure.EnableBanking;

public static class EnableBankingConnectorExtensions
{
    /// <summary>A locally configured application as a connector: its id is the <c>kid</c>, and its name selects the PEM key of <see cref="Signing.PemJwtSigner"/>.</summary>
    public static BankConnector ToConnector(this EnableBankingAppOptions app) => new(app.AppId, app.Name);
}
