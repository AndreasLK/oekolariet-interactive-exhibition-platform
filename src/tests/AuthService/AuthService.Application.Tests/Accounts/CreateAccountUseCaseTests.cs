using AuthService.Application.Accounts;
using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Xunit;

namespace AuthService.Application.Tests.Accounts;

public sealed class CreateAccountUseCaseTests
{
        private const string TEST_PASSWORD = "TestPassword123!";

        [Theory]
        [InlineData(RoleProfile.Administrator, true, false, false, RoleProfile.Administrator, true)]
        [InlineData(RoleProfile.Administrator, true, false, false, RoleProfile.Staff, true)]
        [InlineData(RoleProfile.Administrator, true, false, false, RoleProfile.LimitedStaff, true)]
        [InlineData(RoleProfile.Administrator, false, false, false, RoleProfile.Staff, false)]
        [InlineData(RoleProfile.Staff, true, false, false, RoleProfile.LimitedStaff, false)]
        [InlineData(RoleProfile.Staff, true, true, false, RoleProfile.Staff, true)]
        [InlineData(RoleProfile.Staff, true, true, false, RoleProfile.Administrator, false)]
        [InlineData(RoleProfile.Staff, true, true, true, RoleProfile.Staff, false)]
        public async Task CreatePreventsPrivilegeEscalationAsync(
                RoleProfile actorRole,
                bool isActive,
                bool grantManageAccounts,
                bool denyDeleteGame,
                RoleProfile targetRole,
                bool expected)
        {
                // Arrange
                UserAccount actor = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "TestActor"),
                        role: actorRole);

                if (grantManageAccounts)
                {
                        actor.SetPermissionOverride(
                                permission: Permission.ManageAccounts,
                                isAllowed: true);
                }

                if (denyDeleteGame)
                {
                        actor.SetPermissionOverride(
                                permission: Permission.DeleteGame,
                                isAllowed: false);
                }

                if (!isActive)
                {
                        actor.Deactivate();
                }

                RecordingDependencies dependencies = new(actor);

                CreateAccountUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        username: "NewEmployee",
                        password: TEST_PASSWORD,
                        role: targetRole,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: expected
                                ? AccountWriteStatus.Succeeded
                                : AccountWriteStatus.Forbidden,
                        actual: result.Status);

                Assert.Equal(
                        expected: expected ? 1 : 0,
                        actual: dependencies.CreateCalls);

                if (expected)
                {
                        Assert.NotNull(dependencies.CreatedAccount);

                        Assert.Equal(
                                expected: targetRole,
                                actual: dependencies.CreatedAccount.Role);

                        Assert.True(
                                condition: dependencies.CreatedAccount.IsActive);

                        Assert.Equal(
                                expected: dependencies.CreatedAccount.Id,
                                actual: result.AccountId);
                }
        }


        [Theory]
        [InlineData("", TEST_PASSWORD, RoleProfile.Staff)]
        [InlineData("NewEmployee", "", RoleProfile.Staff)]
        [InlineData("NewEmployee", TEST_PASSWORD, (RoleProfile)999)]
        public async Task InvalidInputDoesNotReachPersistenceAsync(
                string username,
                string password,
                RoleProfile role)
        {
                // Arrange
                UserAccount actor = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "TestAdmin"),
                        role: RoleProfile.Administrator);

                RecordingDependencies dependencies = new(actor);

                CreateAccountUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        username: username,
                        password: password,
                        role: role,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: AccountWriteStatus.ValidationFailed,
                        actual: result.Status);

                Assert.Equal(
                        expected: 0,
                        actual: dependencies.CreateCalls);
        }


        [Fact]
        public async Task MissingActorCannotCreateAccountsAsync()
        {
                // Arrange
                RecordingDependencies dependencies = new(actor: null);

                CreateAccountUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: UserId.CreateNew(),
                        username: "NewEmployee",
                        password: TEST_PASSWORD,
                        role: RoleProfile.Staff,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: AccountWriteStatus.Forbidden,
                        actual: result.Status);

                Assert.Equal(
                        expected: 0,
                        actual: dependencies.CreateCalls);
        }


        private static CreateAccountUseCase CreateSut(
                RecordingDependencies dependencies)
        {
                return new CreateAccountUseCase(
                        accountReader: dependencies,
                        accountCreator: dependencies,
                        transaction: dependencies);
        }


        // Verify that authorization and persistence occur inside the transaction.
        private sealed class RecordingDependencies
                : IUserAccountReader,
                  IUserAccountCreator,
                  IAccountAdministrationTransaction
        {
                private readonly UserAccount? _actor;
                private bool _transactionActive;

                public int CreateCalls { get; private set; }

                public UserAccount? CreatedAccount { get; private set; }

                public RecordingDependencies(UserAccount? actor)
                {
                        this._actor = actor;
                }

                public Task<UserAccount?> FindByIdAsync(
                        UserId userId,
                        CancellationToken cancellationToken = default)
                {
                        Assert.True(condition: this._transactionActive);

                        return Task.FromResult(
                                this._actor?.Id == userId
                                        ? this._actor
                                        : null);
                }

                public Task<AccountWriteResult> CreateAsync(
                        UserAccount account,
                        string password,
                        CancellationToken cancellationToken = default)
                {
                        Assert.True(condition: this._transactionActive);

                        this.CreateCalls++;
                        this.CreatedAccount = account;

                        return Task.FromResult(
                                new AccountWriteResult(
                                        Status: AccountWriteStatus.Succeeded,
                                        AccountId: account.Id));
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
