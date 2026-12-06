using AuthService.Application.Accounts;
using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Xunit;

namespace AuthService.Application.Tests.Accounts;

public sealed class UpdateAccountUseCaseTests
{
        [Theory]
        [InlineData(true, AccountWriteStatus.Succeeded)]
        [InlineData(false, AccountWriteStatus.LastFullyAuthorizedAccount)]
        public async Task DeactivationProtectsLastAdministratorAsync(
                bool anotherAdministratorExists,
                AccountWriteStatus expectedStatus)
        {
                // Arrange
                UserAccount target = CreateAccount(
                        role: RoleProfile.Administrator);

                List<UserAccount> accounts = [target];

                if (anotherAdministratorExists)
                {
                        accounts.Add(
                                CreateAccount(role: RoleProfile.Administrator));
                }

                RecordingDependencies dependencies = new(accounts);

                UpdateAccountUseCase sut = CreateSut(dependencies);

                // Act: The administrator attempts to deactivate itself.
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: target.Id,
                        targetId: target.Id,
                        username: target.Username.Value,
                        role: target.Role,
                        isActive: false,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(expected: expectedStatus, actual: result.Status);

                bool succeeded =
                        expectedStatus == AccountWriteStatus.Succeeded;

                Assert.Equal(
                        expected: succeeded ? 1 : 0,
                        actual: dependencies.UpdateCalls);

                Assert.Equal(
                        expected: succeeded ? 1 : 0,
                        actual: dependencies.RevokeCalls);

                Assert.True(condition: target.IsActive);

                if (succeeded)
                {
                        Assert.NotNull(dependencies.UpdatedAccount);

                        Assert.False(
                                condition: dependencies.UpdatedAccount.IsActive);

                        Assert.Equal(
                                expected: target.Id,
                                actual: dependencies.RevokedAccountId);
                }
        }


        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public async Task StaffCannotTakeControlOfAdministratorAsync(
                bool grantManageAccounts,
                bool administratorIsInactive)
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Staff);

                if (grantManageAccounts)
                {
                        actor.SetPermissionOverride(
                                permission: Permission.ManageAccounts,
                                isAllowed: true);
                }

                UserAccount target = CreateAccount(
                        role: RoleProfile.Administrator);

                if (administratorIsInactive)
                {
                        target.Deactivate();
                }

                RecordingDependencies dependencies = new([actor, target]);

                UpdateAccountUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        username: "ChangedAccount",
                        role: RoleProfile.Staff,
                        isActive: true,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: AccountWriteStatus.Forbidden,
                        actual: result.Status);

                Assert.Equal(expected: 0, actual: dependencies.UpdateCalls);
                Assert.Equal(expected: 0, actual: dependencies.RevokeCalls);
        }


        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task RoleChangeRevokesSessionsButRenameDoesNotAsync(
                bool changeRole)
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Administrator);

                UserAccount target = CreateAccount(
                        role: RoleProfile.Staff);

                RecordingDependencies dependencies = new([actor, target]);

                UpdateAccountUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        username: "RenamedStaff",
                        role: changeRole
                                ? RoleProfile.LimitedStaff
                                : RoleProfile.Staff,
                        isActive: true,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: AccountWriteStatus.Succeeded,
                        actual: result.Status);

                Assert.Equal(expected: 1, actual: dependencies.UpdateCalls);

                Assert.Equal(
                        expected: changeRole ? 1 : 0,
                        actual: dependencies.RevokeCalls);

                Assert.NotNull(dependencies.UpdatedAccount);

                Assert.Equal(
                        expected: "RenamedStaff",
                        actual: dependencies.UpdatedAccount.Username.Value);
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

                UpdateAccountUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        username: target.Username.Value,
                        role: target.Role,
                        isActive: false,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: AccountWriteStatus.Conflict,
                        actual: result.Status);

                Assert.Equal(expected: 1, actual: dependencies.UpdateCalls);
                Assert.Equal(expected: 0, actual: dependencies.RevokeCalls);
        }


        private static UserAccount CreateAccount(RoleProfile role)
        {
                return new UserAccount(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "TestAccount"),
                        role: role);
        }


        private static UpdateAccountUseCase CreateSut(
                RecordingDependencies dependencies)
        {
                return new UpdateAccountUseCase(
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
