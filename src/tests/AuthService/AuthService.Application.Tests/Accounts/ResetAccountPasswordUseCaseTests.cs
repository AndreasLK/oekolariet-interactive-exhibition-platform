using AuthService.Application.Accounts;
using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Xunit;

namespace AuthService.Application.Tests.Accounts;

public sealed class ResetAccountPasswordUseCaseTests
{
        private const string NEW_PASSWORD = "NewPassword123!";


        [Theory]
        [InlineData(RoleProfile.Administrator, RoleProfile.Staff, true, false, true)]
        [InlineData(RoleProfile.Administrator, RoleProfile.Staff, false, false, false)]
        [InlineData(RoleProfile.Staff, RoleProfile.Staff, true, false, false)]
        [InlineData(RoleProfile.Staff, RoleProfile.Administrator, true, true, false)]
        [InlineData(RoleProfile.Staff, RoleProfile.LimitedStaff, true, true, true)]
        public async Task PasswordResetRequiresSufficientPermissionsAsync(
                RoleProfile actorRole,
                RoleProfile targetRole,
                bool isActive,
                bool grantManageAccounts,
                bool expected)
        {
                // Arrange
                UserAccount actor = CreateAccount(role: actorRole);
                UserAccount target = CreateAccount(role: targetRole);

                if (grantManageAccounts)
                {
                        actor.SetPermissionOverride(
                                permission: Permission.ManageAccounts,
                                isAllowed: true);
                }

                if (!isActive)
                {
                        actor.Deactivate();
                }

                RecordingDependencies dependencies = new(
                        actor: actor,
                        target: target);

                ResetAccountPasswordUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        newPassword: NEW_PASSWORD,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: expected
                                ? AccountWriteStatus.Succeeded
                                : AccountWriteStatus.Forbidden,
                        actual: result.Status);

                Assert.Equal(
                        expected: expected ? 1 : 0,
                        actual: dependencies.ResetCalls);

                Assert.Equal(
                        expected: expected ? 1 : 0,
                        actual: dependencies.RevokeCalls);

                if (expected)
                {
                        Assert.Equal(
                                expected: target.Id,
                                actual: dependencies.RevokedAccountId);
                }
        }


        [Theory]
        [InlineData("", true, AccountWriteStatus.Succeeded, AccountWriteStatus.ValidationFailed, 0)]
        [InlineData(NEW_PASSWORD, false, AccountWriteStatus.Succeeded, AccountWriteStatus.NotFound, 0)]
        [InlineData(NEW_PASSWORD, true, AccountWriteStatus.Conflict, AccountWriteStatus.Conflict, 1)]
        public async Task RejectedPasswordResetDoesNotRevokeSessionsAsync(
                string password,
                bool targetExists,
                AccountWriteStatus persistenceStatus,
                AccountWriteStatus expectedStatus,
                int expectedResetCalls)
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: RoleProfile.Administrator);

                UserAccount target = CreateAccount(
                        role: RoleProfile.Staff);

                RecordingDependencies dependencies = new(
                        actor: actor,
                        target: targetExists ? target : null)
                {
                        ResetStatus = persistenceStatus
                };

                ResetAccountPasswordUseCase sut = CreateSut(dependencies);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        newPassword: password,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: expectedStatus,
                        actual: result.Status);

                Assert.Equal(
                        expected: expectedResetCalls,
                        actual: dependencies.ResetCalls);

                Assert.Equal(
                        expected: 0,
                        actual: dependencies.RevokeCalls);
        }


        private static UserAccount CreateAccount(RoleProfile role)
        {
                return new UserAccount(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "TestAccount"),
                        role: role);
        }


        private static ResetAccountPasswordUseCase CreateSut(
                RecordingDependencies dependencies)
        {
                return new ResetAccountPasswordUseCase(
                        accountReader: dependencies,
                        passwordResetter: dependencies,
                        transaction: dependencies,
                        sessionRevoker: dependencies);
        }


        private sealed class RecordingDependencies
                : IUserAccountReader,
                  IUserAccountPasswordResetter,
                  IAccountAdministrationTransaction,
                  IAccountSessionRevoker
        {
                private readonly UserAccount _actor;
                private readonly UserAccount? _target;
                private bool _transactionActive;

                public int ResetCalls { get; private set; }
                public int RevokeCalls { get; private set; }

                public UserId? RevokedAccountId { get; private set; }

                public AccountWriteStatus ResetStatus { get; set; } =
                        AccountWriteStatus.Succeeded;


                public RecordingDependencies(
                        UserAccount actor,
                        UserAccount? target)
                {
                        this._actor = actor;
                        this._target = target;
                }


                public Task<UserAccount?> FindByIdAsync(
                        UserId userId,
                        CancellationToken cancellationToken = default)
                {
                        Assert.True(condition: this._transactionActive);

                        UserAccount? account = this._actor.Id == userId
                                ? this._actor
                                : this._target?.Id == userId
                                        ? this._target
                                        : null;

                        return Task.FromResult(account);
                }


                public Task<AccountWriteResult> ResetPasswordAsync(
                        UserId accountId,
                        string newPassword,
                        CancellationToken cancellationToken = default)
                {
                        Assert.True(condition: this._transactionActive);

                        this.ResetCalls++;

                        return Task.FromResult(
                                new AccountWriteResult(
                                        Status: this.ResetStatus,
                                        AccountId: accountId));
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
