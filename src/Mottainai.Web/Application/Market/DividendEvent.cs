namespace Mottainai.Web.Application.Market;

public sealed record DividendEvent(DateOnly ExDate, decimal Amount);
