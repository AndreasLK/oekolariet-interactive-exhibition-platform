using Microsoft.EntityFrameworkCore;
using ScreenManagerService.Domain.Entities;

namespace ScreenManagerService.Infrastructure.Persistence;

/// <summary>
/// EF Core <see cref="DbContext"/> for <c>ScreenManagerService</c> backed by SQL Server.
/// </summary>
/// <remarks>
/// Manages the relational schema for screen registrations and presence (<see cref="Screens"/>), queued off-LAN
/// commands (<see cref="ScreenCommands"/>), and per-screen ContentService asset allowlists (<see cref="ScreenAllowedAssets"/>).
/// All table mappings, owned types, and indexes are discovered from separate <c>IEntityTypeConfiguration&lt;T&gt;</c>
/// classes in this assembly.
/// </remarks>
public sealed class ScreenManagerDbContext : DbContext
{
        /// <summary>
        /// Initializes a new instance of <see cref="ScreenManagerDbContext"/>.
        /// </summary>
        /// <param name="options">Configured EF Core options (typically SQL Server with transient retry enabled).</param>
        public ScreenManagerDbContext(DbContextOptions<ScreenManagerDbContext> options)
                : base(options: options)
        {
        }

        /// <summary>Gets the registered exhibition screens set (<c>Screens</c> table).</summary>
        public DbSet<Screen> Screens => this.Set<Screen>();

        /// <summary>Gets the queued off-LAN screen commands set (<c>ScreenCommands</c> table).</summary>
        public DbSet<ScreenCommand> ScreenCommands => this.Set<ScreenCommand>();

        /// <summary>Gets the per-screen allowed ContentService image assets set (<c>ScreenAllowedAssets</c> table).</summary>
        public DbSet<ScreenAllowedAsset> ScreenAllowedAssets => this.Set<ScreenAllowedAsset>();

        /// <summary>
        /// Applies all <c>IEntityTypeConfiguration&lt;T&gt;</c> mappings defined in <c>ScreenManagerService.Infrastructure</c>.
        /// </summary>
        /// <param name="modelBuilder">The EF Core model builder used to construct the relational model.</param>
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
                // Discover and apply each entity's configuration class automatically so OnModelCreating stays thin.
                modelBuilder.ApplyConfigurationsFromAssembly(assembly: typeof(ScreenManagerDbContext).Assembly);
        }
}

