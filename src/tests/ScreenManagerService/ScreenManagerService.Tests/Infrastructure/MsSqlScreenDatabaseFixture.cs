using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ScreenManagerService.Infrastructure.Persistence;
using Testcontainers.MsSql;

namespace ScreenManagerService.Tests.Infrastructure;

/// <summary>
/// Ephemeral SQL Server container fixture for <c>ScreenManagerService</c> integration tests.
/// </summary>
public sealed class MsSqlScreenDatabaseFixture : IAsyncLifetime
{
        private const string TEST_DATABASE_NAME = "ScreenManagerTests";

        private readonly MsSqlContainer _container = new MsSqlBuilder(image: "mcr.microsoft.com/mssql/server:2022-latest")
                .Build();

        /// <summary>Gets the active SQL Server connection string targeting the test database.</summary>
        public string ConnectionString { get; private set; } = string.Empty;

        /// <inheritdoc/>
        public async ValueTask InitializeAsync()
        {
                await this._container.StartAsync();

                SqlConnectionStringBuilder builder = new SqlConnectionStringBuilder(connectionString: this._container.GetConnectionString())
                {
                        InitialCatalog = TEST_DATABASE_NAME
                };

                this.ConnectionString = builder.ConnectionString;

                await using ScreenManagerDbContext dbContext = this.CreateDbContext();
                await dbContext.Database.MigrateAsync();
        }

        /// <summary>Creates a new <see cref="ScreenManagerDbContext"/> connected to the test container.</summary>
        public ScreenManagerDbContext CreateDbContext()
        {
                DbContextOptions<ScreenManagerDbContext> options = new DbContextOptionsBuilder<ScreenManagerDbContext>()
                        .UseSqlServer(connectionString: this.ConnectionString)
                        .Options;

                return new ScreenManagerDbContext(options: options);
        }

        /// <summary>Clears all rows between integration tests.</summary>
        public async Task ResetDatabaseAsync()
        {
                await using ScreenManagerDbContext dbContext = this.CreateDbContext();
                await dbContext.Database.ExecuteSqlRawAsync(sql: "DELETE FROM [ScreenCommands]; DELETE FROM [Screens];");
        }

        /// <inheritdoc/>
        public async ValueTask DisposeAsync()
        {
                await this._container.DisposeAsync();
        }
}

