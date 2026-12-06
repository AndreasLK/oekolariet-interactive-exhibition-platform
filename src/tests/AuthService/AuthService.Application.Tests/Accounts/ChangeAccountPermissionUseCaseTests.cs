using AuthService.Application.Accounts;
using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Xunit;

namespace AuthService.Application.Tests.Accounts;

public sealed class ChangeAccountPermissionUseCaseTests
{
        [Theory]
        [InlineData(true, true, 1)]
        [InlineData(false, false, 1)]
        [InlineData(null, true, 0)]
        public async Task PermissionChangeAppliesExpectedAccessAsync(
                bool? isAllowed,
                bool expectedPermission,
                int expectedOverrideCount)
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Administrator);

                UserAccount target = CreateAccount(
                        role: RoleProfile.Staff);

                target.SetPermissionOverride(
                        permission: Permission.PublishGame,
                        isAllowed: false);

                RecordingDependencies dependencies = new([actor, target]);

                ChangeAccountPermissionUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        permission: Permission.PublishGame,
                        isAllowed: isAllowed,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: AccountWriteStatus.Succeeded,
                        actual: result.Status);

                Assert.NotNull(dependencies.UpdatedAccount);

                Assert.Equal(
                        expected: expectedPermission,
                        actual: dependencies.UpdatedAccount.HasPermission(
                                permission: Permission.PublishGame));

                Assert.Equal(
                        expected: expectedOverrideCount,
                        actual: dependencies.UpdatedAccount.PermissionOverrides.Count);

                Assert.Equal(expected: 1, actual: dependencies.UpdateCalls);
                Assert.Equal(expected: 1, actual: dependencies.RevokeCalls);

                Assert.Equal(
                        expected: target.Id,
                        actual: dependencies.RevokedAccountId);

                // The original aggregate remains unchanged.
                Assert.False(condition: target.HasPermission(
                        permission: Permission.PublishGame));
        }


        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task PermissionManagementRequiresBothAdministrativePermissionsAsync(
                bool manageAccounts,
                bool managePermissions)
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Staff);

                actor.SetPermissionOverride(
                        permission: Permission.ManageAccounts,
                        isAllowed: manageAccounts);

                actor.SetPermissionOverride(
                        permission: Permission.ManagePermissions,
                        isAllowed: managePermissions);

                UserAccount target = CreateAccount(
                        role: RoleProfile.LimitedStaff);

                RecordingDependencies dependencies = new([actor, target]);

                ChangeAccountPermissionUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        permission: Permission.PublishGame,
                        isAllowed: true,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                AssertRejected(
                        dependencies: dependencies,
                        result: result,
                        expectedStatus: AccountWriteStatus.Forbidden);
        }


        [Theory]
        [InlineData(true)]
        [InlineData(null)]
        public async Task GrantOrResetCannotEscalatePrivilegesAsync(
                bool? isAllowed)
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Staff);

                actor.SetPermissionOverride(
                        permission: Permission.ManageAccounts,
                        isAllowed: true);

                actor.SetPermissionOverride(
                        permission: Permission.ManagePermissions,
                        isAllowed: true);

                actor.SetPermissionOverride(
                        permission: Permission.DeleteGame,
                        isAllowed: false);

                UserAccount target = CreateAccount(
                        role: RoleProfile.Staff);

                target.SetPermissionOverride(
                        permission: Permission.DeleteGame,
                        isAllowed: false);

                RecordingDependencies dependencies = new([actor, target]);

                ChangeAccountPermissionUseCase sut = CreateSut(dependencies);

                // Act: Both granting and resetting would restore access.
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        permission: Permission.DeleteGame,
                        isAllowed: isAllowed,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                AssertRejected(
                        dependencies: dependencies,
                        result: result,
                        expectedStatus: AccountWriteStatus.Forbidden);
        }


        [Fact]
        public async Task AdministratorPermissionsCannotBeOverriddenAsync()
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Administrator);

                UserAccount target = CreateAccount(
                        role: RoleProfile.Administrator);

                RecordingDependencies dependencies = new([actor, target]);

                ChangeAccountPermissionUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        permission: Permission.PublishGame,
                        isAllowed: false,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                AssertRejected(
                        dependencies: dependencies,
                        result: result,
                        expectedStatus: AccountWriteStatus.ValidationFailed);
        }


        [Fact]
        public async Task LastFullyAuthorizedAccountCannotLosePermissionAsync()
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Staff);

                foreach (Permission permission in Enum.GetValues<Permission>())
                {
                        actor.SetPermissionOverride(
                                permission: permission,
                                isAllowed: true);
                }

                RecordingDependencies dependencies = new([actor]);

                ChangeAccountPermissionUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: actor.Id,
                        permission: Permission.ManagePermissions,
                        isAllowed: false,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                AssertRejected(
                        dependencies: dependencies,
                        result: result,
                        expectedStatus: AccountWriteStatus.LastFullyAuthorizedAccount);

                Assert.True(condition: actor.IsFullyAuthorized());
        }


        [Fact]
        public async Task FailedPersistenceDoesNotRevokeSessionsAsync()
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Administrator);

                UserAccount target = CreateAccount(
                        role: RoleProfile.Staff);

                RecordingDependencies dependencies = new([actor, target])
                {
                        UpdateStatus = AccountWriteStatus.Conflict
                };

                ChangeAccountPermissionUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        permission: Permission.PublishGame,
                        isAllowed: false,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: AccountWriteStatus.Conflict,
                        actual: result.Status);

                Assert.Equal(expected: 1, actual: dependencies.UpdateCalls);
                Assert.Equal(expected: 0, actual: dependencies.RevokeCalls);
        }


        private static void AssertRejected(
                RecordingDependencies dependencies,
                AccountWriteResult result,
                AccountWriteStatus expectedStatus)
        {
                // Rejected operations must not modify accounts or sessions.
                Assert.Equal(
                        expected: expectedStatus,
                        actual: result.Status);

                Assert.Equal(expected: 0, actual: dependencies.UpdateCalls);
                Assert.Equal(expected: 0, actual: dependencies.RevokeCalls);
        }


        private static UserAccount CreateAccount(RoleProfile role)
        {
                return new UserAccount(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "TestAccount"),
                        role: role);
        }


        private static ChangeAccountPermissionUseCase CreateSut(
                RecordingDependencies dependencies)
        {
                return new ChangeAccountPermissionUseCase(
                        accountReader: dependencies,
                        accountUpdater: dependencies,
                        transaction: dependencies,
                        guard: new LastFullyAuthorizedAccountGuard(
                                accountListReader: dependencies),
                        sessionRevoker: dependencies);
        }


        private sealed class RecordingDependencies
                : IUserAccountReader,
                  IUserAccountListReader,
                  IUserAccountUpdater,
                  IAccountAdministrationTransaction,
                  IAccountSessionRevoker
        {
                private readonly IReadOnlyList<UserAccount> _accounts;
                private bool _transactionActive;

                public int UpdateCalls { get; private set; }
                public int RevokeCalls { get; private set; }

                public UserAccount? UpdatedAccount { get; private set; }
                public UserId? RevokedAccountId { get; private set; }

                public AccountWriteStatus UpdateStatus { get; set; } =
                        AccountWriteStatus.Succeeded;

                public RecordingDependencies(
                        IReadOnlyList<UserAccount> accounts)
                {
                        this._accounts = accounts;
                }


                public Task<UserAccount?> FindByIdAsync(
                        UserId userId,
                        CancellationToken cancellationToken = default)
                {
                        Assert.True(condition: this._transactionActive);

                        return Task.FromResult(
                                this._accounts.SingleOrDefault(
                                        account => account.Id == userId));
                }


                public Task<IReadOnlyList<UserAccount>> ListAsync(
                        CancellationToken cancellationToken = default)
                {
                        Assert.True(condition: this._transactionActive);

                        return Task.FromResult(this._accounts);
                }


                public Task<AccountWriteResult> UpdateAsync(
                        UserAccount account,
                        CancellationToken cancellationToken = default)
                {
                        Assert.True(condition: this._transactionActive);

                        this.UpdateCalls++;
                        this.UpdatedAccount = account;

                        return Task.FromResult(
                                new AccountWriteResult(
                                        Status: this.UpdateStatus,
                                        AccountId: account.Id));
                }


                public Task RevokeAllAsync(
                        UserId accountId,
                        CancellationToken cancellationToken = default)
                {
                        Assert.True(condition: this._transactionActive);

                        this.RevokeCalls++;
                        this.RevokedAccountId = accountId;

                        return Task.CompletedTask;
                }


                public async Task<AccountWriteResult> ExecuteAsync(
                        Func<CancellationToken, Task<AccountWriteResult>> operation,
                        CancellationToken cancellationToken = default)
                {
                        this._transactionActive = true;

                        try
                        {
                                return await operation(cancellationToken);
                        }
                        finally
                        {
                                this._transactionActive = false;
                        }
                }
        }
}
