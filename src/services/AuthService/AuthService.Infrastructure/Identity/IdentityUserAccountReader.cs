using AuthService.Application.Accounts;
using AuthService.Application.Authentication;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Identity;

public sealed class IdentityUserAccountReader
        : IUserAccountReader, IUserAccountListReader
{
        private readonly AuthDbContext _dbContext;

        public IdentityUserAccountReader(AuthDbContext dbContext)
        {
                ArgumentNullException.ThrowIfNull(argument: dbContext);

                this._dbContext = dbContext;
        }

        public async Task<UserAccount?> FindByIdAsync(
                UserId userId,
                CancellationToken cancellationToken = default)
        {
                ArgumentNullException.ThrowIfNull(argument: userId);

                AuthIdentityUser? identityUser = await this._dbContext.Users
                        .AsNoTracking()
                        .Include(user => user.PermissionOverrides)
                        .SingleOrDefaultAsync(
                                predicate: user => user.Id == userId.Value,
                                cancellationToken: cancellationToken);

                return identityUser is null
                        ? null
                        : AuthAccountMapper.ToDomain(identityUser);
        }

        public async Task<IReadOnlyList<UserAccount>> ListAsync(
                CancellationToken cancellationToken = default)
        {
                // Read-only queries do not require EF Core change tracking.
                List<AuthIdentityUser> identityUsers =
                        await this._dbContext.Users
                                .AsNoTracking()
                                .Include(user => user.PermissionOverrides)
                                .OrderBy(user => user.UserName)
                                .ThenBy(user => user.Id)
                                .ToListAsync(
                                        cancellationToken: cancellationToken);

                // Keep Identity entities inside Infrastructure.
                return identityUsers
                        .Select(AuthAccountMapper.ToDomain)
                        .ToList()
                        .AsReadOnly();
        }
}
