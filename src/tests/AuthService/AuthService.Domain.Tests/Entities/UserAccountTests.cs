
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Xunit;

namespace AuthService.Domain.Tests.Entities;

public sealed class UserAccountTests
{
        private const string TEST_USERNAME = "TestStaff";

        [Fact]
        public void RestorePreservesPersistedAccountState()
        {
                UserId userId = UserId.CreateNew();
                Username username = Username.Create(value: TEST_USERNAME);

                // Reconstitution must preserve identity and persisted permissions.
                UserAccount account = UserAccount.Restore(
                        id: userId,
                        username: username,
                        role: RoleProfile.Staff,
                        isActive: true,
                        permissionOverrides:
                        [
                                new PermissionOverride(
                                        Permission: Permission.PublishGame,
                                        IsAllowed: false)
                        ]);

                Assert.Equal(expected: userId, actual: account.Id);
                Assert.Equal(expected: username, actual: account.Username);
                Assert.Equal(expected: RoleProfile.Staff, actual: account.Role);
                Assert.True(condition: account.IsActive);

                Assert.False(
                        condition: account.HasPermission(
                                permission: Permission.PublishGame));
        }

        [Fact]
        public void InactiveAccountCannotExerciseAdministratorPermissions()
        {
                UserAccount account = UserAccount.Restore(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.Administrator,
                        isActive: false,
                        permissionOverrides: []);

                // Account status must take precedence over all granted permissions.
                Assert.False(
                        condition: account.HasPermission(
                                permission: Permission.ManageAccounts));
        }



        [Fact]
        public void DeactivateRemovesEffectivePermissions()
        {
                // Arrange
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.Staff);

                // Act
                account.Deactivate();

                // Assert
                Assert.False(condition: account.IsActive);
                Assert.False(condition: account.HasPermission(
                        permission: Permission.PublishGame));
        }


        [Fact]
        public void ActivateRestoresEffectivePermissions()
        {
                // Arrange
                UserAccount account = UserAccount.Restore(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.Staff,
                        isActive: false,
                        permissionOverrides: []);

                // Act
                account.Activate();

                // Assert
                Assert.True(condition: account.IsActive);
                Assert.True(condition: account.HasPermission(
                        permission: Permission.PublishGame));
        }


        [Fact]
        public void RepeatedDeactivationIsIdempotent()
        {
                // Arrange
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.Staff);

                // Act
                account.Deactivate();
                account.Deactivate();

                // Assert
                Assert.False(condition: account.IsActive);
        }


        [Fact]
        public void ReactivationPreservesPermissionOverrides()
        {
                // Arrange
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.Staff);

                account.SetPermissionOverride(
                        permission: Permission.DeleteGame,
                        isAllowed: false);

                // Act
                account.Deactivate();
                account.Activate();
                account.Activate();

                // Assert
                Assert.True(condition: account.IsActive);
                Assert.False(condition: account.HasPermission(
                        permission: Permission.DeleteGame));
        }





        [Fact]
        public void ChangeRoleAppliesNewDefaultPermissions()
        {
                // Arrange
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.Staff);

                // Act
                account.ChangeRole(role: RoleProfile.LimitedStaff);

                // Assert
                Assert.Equal(
                        expected: RoleProfile.LimitedStaff,
                        actual: account.Role);

                Assert.False(condition: account.HasPermission(
                        permission: Permission.PublishGame));
        }


        [Fact]
        public void ChangeRoleClearsPreviousPermissionOverrides()
        {
                // Arrange
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.LimitedStaff);

                account.SetPermissionOverride(
                        permission: Permission.ManageAccounts,
                        isAllowed: true);

                // Act
                account.ChangeRole(role: RoleProfile.Staff);

                // Assert
                Assert.Empty(collection: account.PermissionOverrides);

                Assert.False(condition: account.HasPermission(
                        permission: Permission.ManageAccounts));
        }


        [Fact]
        public void ChangingToSameRolePreservesOverrides()
        {
                // Arrange
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.Staff);

                account.SetPermissionOverride(
                        permission: Permission.DeleteGame,
                        isAllowed: false);

                // Act
                account.ChangeRole(role: RoleProfile.Staff);

                // Assert
                Assert.Single(collection: account.PermissionOverrides);

                Assert.False(condition: account.HasPermission(
                        permission: Permission.DeleteGame));
        }


        [Fact]
        public void InvalidRoleDoesNotChangeAccount()
        {
                // Arrange
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.Staff);

                account.SetPermissionOverride(
                        permission: Permission.DeleteGame,
                        isAllowed: false);

                // Act
                Action act = () => account.ChangeRole(
                        role: (RoleProfile)999);

                // Assert
                Assert.Throws<ArgumentOutOfRangeException>(
                        testCode: act);

                Assert.Equal(
                        expected: RoleProfile.Staff,
                        actual: account.Role);

                Assert.Single(collection: account.PermissionOverrides);
        }


        [Theory]
        [InlineData(RoleProfile.Administrator, true, true)]
        [InlineData(RoleProfile.Administrator, false, false)]
        [InlineData(RoleProfile.Staff, true, false)]
        [InlineData(RoleProfile.LimitedStaff, true, false)]
        public void FullAuthorizationRequiresAllEffectivePermissions(
                RoleProfile role,
                bool isActive,
                bool expected)
        {
                // Arrange
                UserAccount account = UserAccount.Restore(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: role,
                        isActive: isActive,
                        permissionOverrides: []);

                // Act
                bool actual = account.IsFullyAuthorized();

                // Assert
                Assert.Equal(expected: expected, actual: actual);
        }


        [Fact]
        public void StaffCanBecomeFullyAuthorizedThroughOverrides()
        {
                // Arrange
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.Staff);

                // Full authorization depends on permissions, not role names.
                foreach (Permission permission in Enum.GetValues<Permission>())
                {
                        account.SetPermissionOverride(
                                permission: permission,
                                isAllowed: true);
                }

                // Assert
                Assert.True(condition: account.IsFullyAuthorized());

                // Act
                account.SetPermissionOverride(
                        permission: Permission.ManagePermissions,
                        isAllowed: false);

                // Assert
                Assert.False(condition: account.IsFullyAuthorized());
        }

}
