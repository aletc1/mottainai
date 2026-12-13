using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Hosting;

/// <summary>The <c>marketkey</c> route constraint: an ISIN or a seed key. A route template cannot carry the regex itself without escaping every brace and bracket.</summary>
public sealed class MarketKeyRouteConstraint : IRouteConstraint
{
    public const string Name = "marketkey";

    public bool Match(HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection) =>
        values.TryGetValue(routeKey, out var value) && MarketKeys.IsValid(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
}
