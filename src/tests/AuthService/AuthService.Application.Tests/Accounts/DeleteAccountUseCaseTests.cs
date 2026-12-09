using AuthService.Application.Accounts;
using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Xunit;

namespace AuthService.Application.Tests.Accounts;

public sealed class DeleteAccountUseCaseTests
{
        [Theory]
        [InlineData(RoleProfile.Administrator, RoleProfile.Staff, AccountWriteStatus.Succeeded)]
        [InlineData(RoleProfile.Administrator, RoleProfile.Administrator, AccountWriteStatus.Succeeded)]
        [InlineData(RoleProfile.Staff, RoleProfile.Staff, AccountWriteStatus.Forbidden)]
        [InlineData(RoleProfile.Staff, RoleProfile.Administrator, AccountWriteStatus.Forbidden)]
        public async Task DeletionRequiresSufficientPermissionsAsync(
                RoleProfile actorRole,
                RoleProfile targetRole,
                AccountWriteStatus expectedStatus)
        {
                // Arrange
                UserAccount actor = CreateAccount(role: actorRole);
                UserAccount target = CreateAccount(role: targetRole);

                RecordingDependencies dependencies = new([actor, target]);

                DeleteAccountUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(expected: expectedStatus, actual: result.Status);

                Assert.Equal(
                        expected: expectedStatus == AccountWriteStatus.Succeeded ? 1 : 0,
                        actual: dependencies.DeleteCalls);
        }


        [Theory]
        [InlineData(true, AccountWriteStatus.Succeeded)]
        [InlineData(false, AccountWriteStatus.LastFullyAuthorizedAccount)]
        public async Task DeletionProtectsLastFullyAuthorizedAccountAsync(
                bool anotherAdministratorExists,
                AccountWriteStatus expectedStatus)
        {
                // Arrange
                UserAccount administrator = CreateAccount(
                        role: RoleProfile.Administrator);

                List<UserAccount> accounts = [administrator];

                if (anotherAdministratorExists)
                {
                        accounts.Add(
                                CreateAccount(role: RoleProfile.Administrator));
                }

                RecordingDependencies dependencies = new(accounts);

                DeleteAccountUseCase sut = CreateSut(dependencies);

                // Act: Attempt to delete the actor's own account.
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: administrator.Id,
                        targetId: administrator.Id,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(expected: expectedStatus, actual: result.Status);

                Assert.Equal(
                        expected: anotherAdministratorExists ? 1 : 0,
                        actual: dependencies.DeleteCalls);
        }


        [Fact]
        public async Task UnknownAccountReturnsNotFoundAsync()
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Administrator);

                RecordingDependencies dependencies = new([actor]);

                DeleteAccountUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: UserId.CreateNew(),
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: AccountWriteStatus.NotFound,
                        actual: result.Status);

                Assert.Equal(expected: 0, actual: dependencies.DeleteCalls);
        }


        [Fact]
        public async Task PersistenceConflictIsPreservedAsync()
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Administrator);

                UserAccount target = CreateAccount(
                        role: RoleProfile.Staff);

                RecordingDependencies dependencies = new([actor, target])
                {
                        DeleteStatus = AccountWriteStatus.Conflict
                };

                DeleteAccountUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: AccountWriteStatus.Conflict,
                        actual: result.Status);

                Assert.Equal(expected: 1, actual: dependencies.DeleteCalls);
        }


        private static UserAccount CreateAccount(RoleProfile role)
        {
                return new UserAccount(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "TestAccount"),
                        role: role);
        }


        private static DeleteAccountUseCase CreateSut(
                RecordingDependencies dependencies)
        {
                return new DeleteAccountUseCase(
                        accountReader: dependencies,
                        accountDeleter: dependencies,
                        transaction: dependencies,
                        guard: new LastFullyAuthorizedAccountGuard(
                                accountListReader: dependencies));
        }


        private sealed class RecordingDependencies
                : IUserAccountReader,
                  IUserAccountListReader,
                  IUserAccountDeleter,
                  IAccountAdministrationTransaction
        {
                private readonly IReadOnlyList<UserAccount> _accounts;
                private bool _transactionActive;

                public int DeleteCalls { get; private set; }

                public AccountWriteStatus DeleteStatus { get; set; } =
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


                public Task<AccountWriteResult> DeleteAsync(
                        UserId accountId,
                        CancellationToken cancellationToken = default)
                {
                        Assert.True(condition: this._transactionActive);

                        this.DeleteCalls++;

                        return Task.FromResult(
                                new AccountWriteResult(
                                        Status: this.DeleteStatus,
                                        AccountId: accountId));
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
