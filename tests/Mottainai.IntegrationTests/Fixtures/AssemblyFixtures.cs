using Mottainai.IntegrationTests.Fixtures;

// One PostgreSQL container for the whole run, shared by every test class; each class gets its own database (a copy of a migrated template),
// so the classes run in parallel (one class is one xUnit collection).
[assembly: AssemblyFixture(typeof(PostgresFixture))]
