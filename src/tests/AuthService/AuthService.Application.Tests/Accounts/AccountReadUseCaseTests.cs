using AuthService.Application.Accounts;
using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Xunit;

namespace AuthService.Application.Tests.Accounts;

public sealed class AccountReadUseCaseTests
{
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task ListAccountsRequiresPermissionAsync(
                bool isAuthorized)
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: isAuthorized
                                ? RoleProfile.Administrator
                                : RoleProfile.Staff);

                UserAccount target = CreateAccount(
                        role: RoleProfile.LimitedStaff);

                RecordingAccountReader reader = new(actor, target);

                ListAccountsUseCase sut = new(
                        authorizer: new AccountAdministrationAuthorizer(reader),
                        accountListReader: reader);

                // Act
                var result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: isAuthorized,
                        actual: result.IsAuthorized);

                // Unauthorized callers must never trigger the list query.
                Assert.Equal(
                        expected: isAuthorized ? 1 : 0,
                        actual: reader.ListCalls);

                if (isAuthorized)
                {
                        Assert.NotNull(result.Value);
                        Assert.Equal(expected: 2, actual: result.Value.Count);
                }
                else
                {
                        Assert.Null(result.Value);
                }
        }


        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task GetAccountProtectsTargetInformationAsync(
                bool isAuthorized,
                bool targetExists)
        {
                // Arrange
                UserAccount actor = CreateAccount(
                        role: isAuthorized
                                ? RoleProfile.Administrator
                                : RoleProfile.Staff);

                UserAccount target = CreateAccount(
                        role: RoleProfile.LimitedStaff);

                RecordingAccountReader reader = new(
                        actor: actor,
                        target: targetExists ? target : null);

                GetAccountUseCase sut = new(
                        authorizer: new AccountAdministrationAuthorizer(reader),
                        accountReader: reader);

                // Act
                var result = await sut.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(
                        expected: isAuthorized,
                        actual: result.IsAuthorized);

                // The first lookup identifies the actor.
                // Only authorized callers may perform a second lookup.
                Assert.Equal(
                        expected: isAuthorized ? 2 : 1,
                        actual: reader.FindCalls);

                if (isAuthorized && targetExists)
                {
                        Assert.Same(
                                expected: target,
                                actual: result.Value);
                }
                else
                {
                        Assert.Null(result.Value);
                }
        }


        private static UserAccount CreateAccount(RoleProfile role)
        {
                return new UserAccount(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "TestAccount"),
                        role: role);
        }


        // A recording test double verifies both results and interactions.
        private sealed class RecordingAccountReader
                : IUserAccountReader, IUserAccountListReader
        {
                private readonly UserAccount _actor;
                private readonly UserAccount? _target;

                public int FindCalls { get; private set; }
                public int ListCalls { get; private set; }

                public RecordingAccountReader(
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
                        cancellationToken.ThrowIfCancellationRequested();

                        this.FindCalls++;

                        UserAccount? result = null;

                        if (this._actor.Id == userId)
                        {
                                result = this._actor;
                        }
                        else if (this._target?.Id == userId)
                        {
                                result = this._target;
                        }

                        return Task.FromResult(result);
                }

                public Task<IReadOnlyList<UserAccount>> ListAsync(
                        CancellationToken cancellationToken = default)
                {
                        cancellationToken.ThrowIfCancellationRequested();

                        this.ListCalls++;

                        List<UserAccount> accounts = [this._actor];

                        if (this._target is not null)
                        {
                                accounts.Add(this._target);
                        }

                        return Task.FromResult<IReadOnlyList<UserAccount>>(
                                accounts.AsReadOnly());
                }
        }
}
