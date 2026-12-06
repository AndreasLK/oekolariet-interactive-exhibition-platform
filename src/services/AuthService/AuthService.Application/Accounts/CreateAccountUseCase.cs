using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

public sealed class CreateAccountUseCase
{
        private readonly IUserAccountReader _accountReader;
        private readonly IUserAccountCreator _accountCreator;
        private readonly IAccountAdministrationTransaction _transaction;

        public CreateAccountUseCase(
                IUserAccountReader accountReader,
                IUserAccountCreator accountCreator,
                IAccountAdministrationTransaction transaction)
        {
                this._accountReader = accountReader;
                this._accountCreator = accountCreator;
                this._transaction = transaction;
        }


        public Task<AccountWriteResult> ExecuteAsync(
                UserId actorId,
                string username,
                string password,
                RoleProfile role,
                CancellationToken cancellationToken = default)
        {
                // Authorization and persistence share one transaction boundary.
                return this._transaction.ExecuteAsync(
                        operation: token => this.CreateAsync(
                                actorId: actorId,
                                username: username,
                                password: password,
                                role: role,
                                cancellationToken: token),
                        cancellationToken: cancellationToken);
        }


        private async Task<AccountWriteResult> CreateAsync(
                UserId actorId,
                string username,
                string password,
                RoleProfile role,
                CancellationToken cancellationToken)
        {
                UserAccount? actor = await this._accountReader.FindByIdAsync(
                        userId: actorId,
                        cancellationToken: cancellationToken);

                // Fail closed using the actor's current effective permissions.
                if (actor is null || !actor.HasPermission(
                        permission: Permission.ManageAccounts))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Forbidden);
                }

                if (string.IsNullOrWhiteSpace(value: username)
                        || string.IsNullOrWhiteSpace(value: password)
                        || !Enum.IsDefined(value: role))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.ValidationFailed);
                }

                if (!CanAssignRole(actor: actor, role: role))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Forbidden);
                }

                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: username),
                        role: role);

                // Identity owns credential validation and password hashing.
                return await this._accountCreator.CreateAsync(
                        account: account,
                        password: password,
                        cancellationToken: cancellationToken);
        }


        private static bool CanAssignRole(
                UserAccount actor,
                RoleProfile role)
        {
                if (role == RoleProfile.Administrator
                        && !actor.HasPermission(
                                permission: Permission.ManagePermissions))
                {
                        return false;
                }

                // Never grant permissions the actor does not possess.
                return Enum.GetValues<Permission>()
                        .Where(permission =>
                                DefaultPermissionPolicy.HasPermission(
                                        role: role,
                                        permission: permission))
                        .All(permission => actor.HasPermission(
                                permission: permission));
        }
}
