
using AuthService.Domain.Authorization;
using AuthService.Domain.ValueObjects;

namespace AuthService.Domain.Entities;

public sealed class UserAccount
{
        private const string ADMIN_PERMISSIONS_FIXED =
                "Administrator permissions cannot be overridden.";

        private readonly List<PermissionOverride> _permissionOverrides = [];

        public UserId Id { get; }
        public Username Username { get; private set; }
        public RoleProfile Role { get; private set; }
        public bool IsActive { get; private set; }

        public IReadOnlyCollection<PermissionOverride> PermissionOverrides =>
                this._permissionOverrides.AsReadOnly();

        public UserAccount(
                UserId id,
                Username username,
                RoleProfile role)
        {
                ArgumentNullException.ThrowIfNull(argument: id);
                ArgumentNullException.ThrowIfNull(argument: username);

                if (!Enum.IsDefined(value: role))
                {
                        throw new ArgumentOutOfRangeException(
                                paramName: nameof(role));
                }

                this.Id = id;
                this.Username = username;
                this.Role = role;
                this.IsActive = true;
        }

        public void Rename(Username username)
        {
                ArgumentNullException.ThrowIfNull(argument: username);

                this.Username = username;
        }



        // Idempotent state transitions preserve existing permissions.
        public void Activate()
        {
                this.IsActive = true;
        }


        public void Deactivate()
        {
                this.IsActive = false;
        }

        public void ChangeRole(RoleProfile role)
        {
                if (!Enum.IsDefined(value: role))
                {
                        throw new ArgumentOutOfRangeException(
                                paramName: nameof(role));
                }

                // Preserve overrides when the role remains unchanged.
                if (this.Role == role)
                {
                        return;
                }

                this.Role = role;

                // Least Privilege: Prevent old overrides from carrying over.
                this._permissionOverrides.Clear();
        }


        public bool IsFullyAuthorized()
        {
                // Evaluate effective permissions instead of relying on role names.
                return Enum.GetValues<Permission>()
                        .All(permission => this.HasPermission(
                                permission: permission));
        }


        public bool HasPermission(Permission permission)
        {
                if (!Enum.IsDefined(value: permission))
                {
                        throw new ArgumentOutOfRangeException(
                                paramName: nameof(permission));
                }

                if (!this.IsActive)
                {
                        return false;
                }

                PermissionOverride? permissionOverride =
                        this._permissionOverrides.FirstOrDefault(
                                predicate: item => item.Permission == permission);

                if (permissionOverride is not null)
                {
                        return permissionOverride.IsAllowed;
                }

                return DefaultPermissionPolicy.HasPermission(
                        role: this.Role,
                        permission: permission);
        }

        public void SetPermissionOverride(
                Permission permission,
                bool isAllowed)
        {
                if (!Enum.IsDefined(value: permission))
                {
                        throw new ArgumentOutOfRangeException(
                                paramName: nameof(permission));
                }

                if (this.Role == RoleProfile.Administrator)
                {
                        throw new InvalidOperationException(
                                message: ADMIN_PERMISSIONS_FIXED);
                }

                this._permissionOverrides.RemoveAll(
                        match: item => item.Permission == permission);

                this._permissionOverrides.Add(
                        item: new PermissionOverride(
                                Permission: permission,
                                IsAllowed: isAllowed));
        }

        public void ResetPermissionOverride(Permission permission)
        {
                if (!Enum.IsDefined(value: permission))
                {
                        throw new ArgumentOutOfRangeException(
                                paramName: nameof(permission));
                }

                this._permissionOverrides.RemoveAll(
                        match: item => item.Permission == permission);
        }


        public static UserAccount Restore(
                UserId id,
                Username username,
                RoleProfile role,
                bool isActive,
                IEnumerable<PermissionOverride> permissionOverrides)
        {
                ArgumentNullException.ThrowIfNull(argument: permissionOverrides);

                UserAccount account = new(
                        id: id,
                        username: username,
                        role: role);

                // Reconstitution restores persisted state without performing a new business operation.
                account.IsActive = isActive;

                foreach (PermissionOverride permissionOverride in permissionOverrides)
                {
                        account.SetPermissionOverride(
                                permission: permissionOverride.Permission,
                                isAllowed: permissionOverride.IsAllowed);
                }

                return account;
        }


}
