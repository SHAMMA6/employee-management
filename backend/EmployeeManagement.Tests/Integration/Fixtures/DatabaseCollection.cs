namespace EmployeeManagement.Tests.Integration.Fixtures;

/// <summary>All database tests share one fixture and never run in parallel with each other (PLAN §10).</summary>
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<SqlServerDatabaseFixture>
{
    public const string Name = "Database";
}

/// <summary>Base for database tests: every test starts from the baseline (roles + admin).</summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public abstract class DatabaseTestBase(SqlServerDatabaseFixture fixture) : IAsyncLifetime
{
    protected SqlServerDatabaseFixture Fixture { get; } = fixture;

    public Task InitializeAsync() => Fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;
}
