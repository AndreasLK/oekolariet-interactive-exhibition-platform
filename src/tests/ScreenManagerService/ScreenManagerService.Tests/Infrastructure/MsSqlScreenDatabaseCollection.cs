namespace ScreenManagerService.Tests.Infrastructure;

/// <summary>
/// Shared xUnit collection for SQL Server container integration tests.
/// </summary>
[CollectionDefinition(name: NAME)]
public sealed class MsSqlScreenDatabaseCollection : ICollectionFixture<MsSqlScreenDatabaseFixture>
{
        /// <summary>Collection identifier.</summary>
        public const string NAME = "MsSqlScreenDatabase";
}

