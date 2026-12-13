namespace Mottainai.Web.Application.Market;

public sealed record IntradayBar(DateTimeOffset Time, decimal Open, decimal High, decimal Low, decimal Close, long Volume);
