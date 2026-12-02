namespace ScreenManagerService.Infrastructure.Persistence;

/// <summary>
/// Centralizes SQL Server database table names, error codes, and connection retry constants for
/// <c>ScreenManagerService.Infrastructure</c>.
/// </summary>
/// <remarks>
/// Shared across <see cref="ScreenManagerDbContext"/> entity configurations, EF Core DI setup, and SQL Server
/// repository exception filters to keep schema identifiers and retry limits consistent.
/// </remarks>
public static class PersistenceConstants
{
        /// <summary>Configuration connection string key under <c>ConnectionStrings</c> for the SQL Server database.</summary>
        public const string CONNECTION_STRING_NAME = "ScreenManagerDatabase";

        /// <summary>SQL Server table name storing <see cref="Domain.Entities.Screen"/> aggregates.</summary>
        public const string SCREENS_TABLE_NAME = "Screens";

        /// <summary>SQL Server table name storing queued off-LAN <see cref="Domain.Entities.ScreenCommand"/> records.</summary>
        public const string SCREEN_COMMANDS_TABLE_NAME = "ScreenCommands";

        /// <summary>SQL Server table name storing per-screen ContentService image allowlists (<see cref="Domain.Entities.ScreenAllowedAsset"/>).</summary>
        public const string SCREEN_ALLOWED_ASSETS_TABLE_NAME = "ScreenAllowedAssets";

        /// <summary>
        /// SQL Server error number (<c>2601</c>) raised when inserting a duplicate key into a unique index
        /// (such as <c>IX_Screens_NodeId</c> or <c>IX_Screens_MacAddress</c>).
        /// </summary>
        public const int SQL_UNIQUE_INDEX_VIOLATION = 2601;

        /// <summary>
        /// SQL Server error number (<c>2627</c>) raised when violating a primary key or unique constraint
        /// (such as <c>PK_Screens</c>).
        /// </summary>
        public const int SQL_PRIMARY_KEY_VIOLATION = 2627;

        /// <summary>
        /// Maximum transient retry count configured on EF Core's SQL Server execution strategy
        /// (<c>EnableRetryOnFailure</c>).
        /// </summary>
        public const int DEFAULT_MAX_RETRY_COUNT = 5;
}

