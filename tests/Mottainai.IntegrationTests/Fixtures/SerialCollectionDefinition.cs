namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>
/// The classes that cannot share the process with other tests: they listen to process-wide telemetry (a meter, an activity source) and would also
/// count what concurrent tests emit, or they time something. xUnit runs this collection on its own, after the parallel ones.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SerialCollectionDefinition
{
    public const string Name = "Serial";
}
