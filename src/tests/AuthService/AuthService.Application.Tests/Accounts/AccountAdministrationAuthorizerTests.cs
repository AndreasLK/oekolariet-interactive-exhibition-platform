using AuthService.Application.Accounts;
using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Xunit;

namespace AuthService.Application.Tests.Accounts;

public sealed class AccountAdministrationAuthorizerTests
{
        [Theory]
        [InlineData(RoleProfile.Administrator, true, null, true)]
        [InlineData(RoleProfile.Administrator, false, null, false)]
        [InlineData(RoleProfile.Staff, true, null, false)]
        [InlineData(RoleProfile.Staff, true, true, true)]
        [InlineData(RoleProfile.Staff, true, false, false)]
        [InlineData(RoleProfile.Staff, false, true, false)]
        public async Task AuthorizationUsesCurrentEffectivePermissionsAsync(
                RoleProfile role,
                bool isActive,
                bool? permissionOverride,
                bool expected)
        {
                // Arrange
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "TestActor"),
                        role: role);

                if (permissionOverride.HasValue)
                {
                        account.SetPermissionOverride(
                                permission: Permission.ManageAccounts,
                                isAllowed: permissionOverride.Value);
                }

                if (!isActive)
                {
                        account.Deactivate();
                }

                AccountAdministrationAuthorizer sut = new(
                        accountReader: new StubAccountReader(account));

                // Act
                bool actual = await sut.HasPermissionAsync(
                        actorId: account.Id,
                        permission: Permission.ManageAccounts,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(expected: expected, actual: actual);
        }


        [Fact]
        public async Task MissingAccountIsDeniedAccessAsync()
        {
                // Arrange
                AccountAdministrationAuthorizer sut = new(
                        accountReader: new StubAccountReader(account: null));

                // Act
                bool actual = await sut.HasPermissionAsync(
                        actorId: UserId.CreateNew(),
                        permission: Permission.ManageAccounts,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.False(condition: actual);
        }


        private sealed class StubAccountReader : IUserAccountReader
        {
                private readonly UserAccount? _account;

                public StubAccountReader(UserAccount? account)
                {
                        this._account = account;
                }

                public Task<UserAccount?> FindByIdAsync(
                        UserId userId,
                        CancellationToken cancellationToken = default)
                {
                        cancellationToken.ThrowIfCancellationRequested();

                        return Task.FromResult(
                                this._account?.Id == userId
                                        ? this._account
                                        : null);
                }
        }
}
