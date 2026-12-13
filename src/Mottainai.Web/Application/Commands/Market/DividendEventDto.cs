namespace Mottainai.Web.Application.Commands.Market;

public sealed record DividendEventDto(DateOnly ExDate, decimal Amount, string? Currency);
