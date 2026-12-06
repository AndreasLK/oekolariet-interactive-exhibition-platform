using AuthService.Application.Accounts;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Xunit;

namespace AuthService.Application.Tests.Accounts;

public sealed class LastFullyAuthorizedAccountGuardTests
{
        [Theory]
        [InlineData(true, true)]
        [InlineData(false, false)]
        public async Task DeactivationRequiresAnotherFullyAuthorizedAccountAsync(
                bool anotherAdministratorExists,
                bool expected)
        {
                // Arrange
                UserAccount persistedAccount =
                        CreateAccount(RoleProfile.Administrator);

                UserAccount proposedAccount = UserAccount.Restore(
                        id: persistedAccount.Id,
                        username: persistedAccount.Username,
                        role: persistedAccount.Role,
                        isActive: persistedAccount.IsActive,
                        permissionOverrides: []);

                proposedAccount.Deactivate();

                List<UserAccount> accounts = [persistedAccount];

                if (anotherAdministratorExists)
                {
                        accounts.Add(
                                CreateAccount(RoleProfile.Administrator));
                }

                LastFullyAuthorizedAccountGuard sut = new(
                        accountListReader: new StubAccountListReader(accounts));

                // Act
                bool actual = await sut.CanUpdateAsync(
                        proposedAccount: proposedAccount,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(expected: expected, actual: actual);
        }


        [Fact]
        public async Task InactiveAdministratorDoesNotSatisfyInvariantAsync()
        {
                // Arrange
                UserAccount target =
                        CreateAccount(RoleProfile.Administrator);

                UserAccount inactiveAdministrator =
                        CreateAccount(RoleProfile.Administrator);

                inactiveAdministrator.Deactivate();

                LastFullyAuthorizedAccountGuard sut = new(
                        accountListReader: new StubAccountListReader(
                                [target, inactiveAdministrator]));

                // Act
                bool actual = await sut.CanDeleteAsync(
                        targetId: target.Id,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.False(condition: actual);
        }


        [Fact]
        public async Task FullyAuthorizedStaffCanSatisfyInvariantAsync()
        {
                // Arrange
                UserAccount administrator =
                        CreateAccount(RoleProfile.Administrator);

                UserAccount staff =
                        CreateAccount(RoleProfile.Staff);

                // Effective permissions matter more than role names.
                foreach (Permission permission in Enum.GetValues<Permission>())
                {
                        staff.SetPermissionOverride(
                                permission: permission,
                                isAllowed: true);
                }

                LastFullyAuthorizedAccountGuard sut = new(
                        accountListReader: new StubAccountListReader(
                                [administrator, staff]));

                // Act
                bool actual = await sut.CanDeleteAsync(
                        targetId: administrator.Id,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.True(condition: actual);
        }


        [Fact]
        public async Task DemotingLastAdministratorIsRejectedAsync()
        {
                // Arrange
                UserAccount administrator =
                        CreateAccount(RoleProfile.Administrator);

                LastFullyAuthorizedAccountGuard sut = new(
                        accountListReader: new StubAccountListReader(
                                [administrator]));

                administrator.ChangeRole(
                        role: RoleProfile.Staff);

                // Act
                bool actual = await sut.CanUpdateAsync(
                        proposedAccount: administrator,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.False(condition: actual);
        }


        [Fact]
        public async Task RemovingPermissionFromLastAuthorizedAccountIsRejectedAsync()
        {
                // Arrange
                UserAccount staff =
                        CreateAccount(RoleProfile.Staff);

                foreach (Permission permission in Enum.GetValues<Permission>())
                {
                        staff.SetPermissionOverride(
                                permission: permission,
                                isAllowed: true);
                }

                Assert.True(condition: staff.IsFullyAuthorized());

                LastFullyAuthorizedAccountGuard sut = new(
                        accountListReader: new StubAccountListReader([staff]));

                staff.SetPermissionOverride(
                        permission: Permission.ManagePermissions,
                        isAllowed: false);

                // Act
                bool actual = await sut.CanUpdateAsync(
                        proposedAccount: staff,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.False(condition: actual);
        }


        [Fact]
        public async Task FullyAuthorizedProposedStateSatisfiesInvariantAsync()
        {
                // Arrange
                UserAccount administrator =
                        CreateAccount(RoleProfile.Administrator);

                StubAccountListReader reader = new([]);

                LastFullyAuthorizedAccountGuard sut = new(
                        accountListReader: reader);

                // Act
                bool actual = await sut.CanUpdateAsync(
                        proposedAccount: administrator,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.True(condition: actual);

                // No additional query is needed when the invariant is satisfied.
                Assert.Equal(expected: 0, actual: reader.ListCalls);
        }


        private static UserAccount CreateAccount(RoleProfile role)
        {
                return new UserAccount(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "TestAccount"),
                        role: role);
        }


        private sealed class StubAccountListReader
                : IUserAccountListReader
        {
                private readonly IReadOnlyList<UserAccount> _accounts;

                public int ListCalls { get; private set; }

                public StubAccountListReader(
                        IReadOnlyList<UserAccount> accounts)
                {
                        this._accounts = accounts;
                }

                public Task<IReadOnlyList<UserAccount>> ListAsync(
                        CancellationToken cancellationToken = default)
                {
                        cancellationToken.ThrowIfCancellationRequested();

                        this.ListCalls++;

                        return Task.FromResult(this._accounts);
                }
        }
}
