namespace Mottainai.MarketTools.Fundamentals;

/// <summary><c>probe-sec bulk|concepts|universe</c>: the US half of the spike (questions 1 to 5 and 13).</summary>
internal static class SecProbe
{
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        var step = args.Length > 1 ? args[1] : string.Empty;
        if (step is not ("bulk" or "concepts" or "universe"))
        {
            Console.Error.WriteLine("usage: probe-sec bulk|concepts|universe [--refresh] [--sample 200] [--no-figi] [--input <fixtures dir or file>]");

            return 2;
        }

        await using var services = ToolHost.BuildServices(args);
        if (step == "concepts" && Commands.Option(args, "--input") is not null)
        {
            return await SecConcepts.RunAsync(args, null, cancellationToken);
        }

        using var sec = SecSource.Create(services);
        if (sec is null)
        {
            return 2;
        }

        return step switch
        {
            "bulk" => await SecBulk.RunAsync(args, sec, cancellationToken),
            "concepts" => await SecConcepts.RunAsync(args, sec, cancellationToken),
            _ => await SecUniverse.RunAsync(args, services, sec, cancellationToken),
        };
    }
}
