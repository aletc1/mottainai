using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed record StartBankConnection(Guid ConnectorId, string AspspName, string Country, string PsuType)
    : IRequest<StartBankConnection, ValueTask<Result<StartedConnectionDto>>>;
