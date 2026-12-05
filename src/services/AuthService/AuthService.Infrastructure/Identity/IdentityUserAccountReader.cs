
using AuthService.Application.Authentication;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Identity;

public sealed class IdentityUserAccountReader : IUserAccountReader
{
        private readonly AuthDbContext _dbContext;

        public IdentityUserAccountReader(AuthDbContext dbContext)
        {
                ArgumentNullException.ThrowIfNull(dbContext);

                this._dbContext = dbContext;
        }

        public async Task<UserAccount?> FindByIdAsync(
            UserId userId,
            CancellationToken cancellationToken = default)
        {
                ArgumentNullException.ThrowIfNull(userId);

                // Load the current account and its individual permissions.
                AuthIdentityUser? identityUser = await this._dbContext.Users
                    .AsNoTracking()
                    .Include(user => user.PermissionOverrides)
                    .SingleOrDefaultAsync(
                        predicate: user => user.Id == userId.Value,
                        cancellationToken: cancellationToken);

                // Keep EF Core and Identity outside Application and Domain.
                return identityUser is null
                    ? null
                    : AuthAccountMapper.ToDomain(identityUser);
        }
}
