using AuthService.API.Contracts.Accounts;
using AuthService.Application.Accounts;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.API.Controllers;

[ApiController]
[Route("api/accounts")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountsController : ControllerBase
{
        private readonly ListAccountsUseCase _listAccountsUseCase;
        private readonly GetAccountUseCase _getAccountUseCase;
        private readonly CreateAccountUseCase _createAccountUseCase;
        private readonly UpdateAccountUseCase _updateAccountUseCase;
        private readonly DeleteAccountUseCase _deleteAccountUseCase;
        private readonly ChangeAccountPermissionUseCase _changePermissionUseCase;
        private readonly ResetAccountPasswordUseCase _resetPasswordUseCase;


        public AccountsController(
                ListAccountsUseCase listAccountsUseCase,
                GetAccountUseCase getAccountUseCase,
                CreateAccountUseCase createAccountUseCase,
                UpdateAccountUseCase updateAccountUseCase,
                DeleteAccountUseCase deleteAccountUseCase,
                ChangeAccountPermissionUseCase changePermissionUseCase,
                ResetAccountPasswordUseCase resetPasswordUseCase)
        {
                this._listAccountsUseCase = listAccountsUseCase;
                this._getAccountUseCase = getAccountUseCase;
                this._createAccountUseCase = createAccountUseCase;
                this._updateAccountUseCase = updateAccountUseCase;
                this._deleteAccountUseCase = deleteAccountUseCase;
                this._changePermissionUseCase = changePermissionUseCase;
                this._resetPasswordUseCase = resetPasswordUseCase;
        }


        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<AccountResponse>>> ListAsync(
                CancellationToken cancellationToken)
        {
                UserId? actorId = this.GetActorId();

                if (actorId is null)
                {
                        return this.Unauthorized();
                }

                AccountReadResult<IReadOnlyList<UserAccount>> result =
                        await this._listAccountsUseCase.ExecuteAsync(
                                actorId: actorId,
                                cancellationToken: cancellationToken);

                if (!result.IsAuthorized)
                {
                        return this.Forbid();
                }

                return this.Ok(result.Value!
                        .Select(AccountResponse.FromDomain)
                        .ToArray());
        }


        [HttpGet("{id:guid}", Name = "GetAccount")]
        public async Task<ActionResult<AccountResponse>> GetAsync(
                Guid id,
                CancellationToken cancellationToken)
        {
                UserId? actorId = this.GetActorId();

                if (actorId is null)
                {
                        return this.Unauthorized();
                }

                if (id == Guid.Empty)
                {
                        return this.BadRequest();
                }

                AccountReadResult<UserAccount> result =
                        await this._getAccountUseCase.ExecuteAsync(
                                actorId: actorId,
                                targetId: UserId.From(value: id),
                                cancellationToken: cancellationToken);

                if (!result.IsAuthorized)
                {
                        return this.Forbid();
                }

                if (result.Value is null)
                {
                        return this.NotFound();
                }

                return this.Ok(AccountResponse.FromDomain(result.Value));
        }


        [HttpPost]
        public async Task<IActionResult> CreateAsync(
                [FromBody] CreateAccountRequest request,
                CancellationToken cancellationToken)
        {
                UserId? actorId = this.GetActorId();

                if (actorId is null)
                {
                        return this.Unauthorized();
                }

                if (!TryParseNamedEnum(
                        value: request.Role,
                        result: out RoleProfile role))
                {
                        return this.BadRequest();
                }

                AccountWriteResult result =
                        await this._createAccountUseCase.ExecuteAsync(
                                actorId: actorId,
                                username: request.Username,
                                password: request.Password,
                                role: role,
                                cancellationToken: cancellationToken);

                if (result.Status != AccountWriteStatus.Succeeded)
                {
                        return this.MapWriteResult(result);
                }

                UserId accountId = result.AccountId
                        ?? throw new InvalidOperationException(
                                message: "Created account ID is missing.");

                // REST: Return the location of the newly created resource.
                return this.CreatedAtRoute(
                        routeName: "GetAccount",
                        routeValues: new { id = accountId.Value },
                        value: new { id = accountId.Value });
        }


        [HttpPut("{id:guid}")]
        public async Task<IActionResult> UpdateAsync(
                Guid id,
                [FromBody] UpdateAccountRequest request,
                CancellationToken cancellationToken)
        {
                UserId? actorId = this.GetActorId();

                if (actorId is null)
                {
                        return this.Unauthorized();
                }

                if (id == Guid.Empty
                        || !request.IsActive.HasValue
                        || !TryParseNamedEnum(
                                value: request.Role,
                                result: out RoleProfile role))
                {
                        return this.BadRequest();
                }

                AccountWriteResult result =
                        await this._updateAccountUseCase.ExecuteAsync(
                                actorId: actorId,
                                targetId: UserId.From(value: id),
                                username: request.Username,
                                role: role,
                                isActive: request.IsActive.Value,
                                cancellationToken: cancellationToken);

                return this.MapWriteResult(result);
        }


        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteAsync(
                Guid id,
                CancellationToken cancellationToken)
        {
                UserId? actorId = this.GetActorId();

                if (actorId is null)
                {
                        return this.Unauthorized();
                }

                if (id == Guid.Empty)
                {
                        return this.BadRequest();
                }

                AccountWriteResult result =
                        await this._deleteAccountUseCase.ExecuteAsync(
                                actorId: actorId,
                                targetId: UserId.From(value: id),
                                cancellationToken: cancellationToken);

                return this.MapWriteResult(result);
        }


        [HttpPut("{id:guid}/permissions/{permission}")]
        public async Task<IActionResult> ChangePermissionAsync(
                Guid id,
                string permission,
                [FromBody] ChangeAccountPermissionRequest request,
                CancellationToken cancellationToken)
        {
                UserId? actorId = this.GetActorId();

                if (actorId is null)
                {
                        return this.Unauthorized();
                }

                if (id == Guid.Empty
                        || !TryParseNamedEnum(
                                value: permission,
                                result: out Permission parsedPermission))
                {
                        return this.BadRequest();
                }

                AccountWriteResult result =
                        await this._changePermissionUseCase.ExecuteAsync(
                                actorId: actorId,
                                targetId: UserId.From(value: id),
                                permission: parsedPermission,
                                isAllowed: request.IsAllowed,
                                cancellationToken: cancellationToken);

                return this.MapWriteResult(result);
        }


        [HttpPut("{id:guid}/password")]
        public async Task<IActionResult> ResetPasswordAsync(
                Guid id,
                [FromBody] ResetAccountPasswordRequest request,
                CancellationToken cancellationToken)
        {
                UserId? actorId = this.GetActorId();

                if (actorId is null)
                {
                        return this.Unauthorized();
                }

                if (id == Guid.Empty)
                {
                        return this.BadRequest();
                }

                AccountWriteResult result =
                        await this._resetPasswordUseCase.ExecuteAsync(
                                actorId: actorId,
                                targetId: UserId.From(value: id),
                                newPassword: request.NewPassword,
                                cancellationToken: cancellationToken);

                return this.MapWriteResult(result);
        }


        private UserId? GetActorId()
        {
                // Never trust a client-supplied actor identity.
                string? subject = this.User.FindFirst("sub")?.Value;

                if (!Guid.TryParse(subject, out Guid id)
                        || id == Guid.Empty)
                {
                        return null;
                }

                return UserId.From(value: id);
        }


        private static bool TryParseNamedEnum<TEnum>(
                string value,
                out TEnum result)
                where TEnum : struct, Enum
        {
                // Accept named values, but reject numeric enum representations.
                return Enum.TryParse(
                                value: value,
                                ignoreCase: true,
                                result: out result)
                        && Enum.IsDefined(result)
                        && string.Equals(
                                a: Enum.GetName(result),
                                b: value,
                                comparisonType: StringComparison.OrdinalIgnoreCase);
        }


        private IActionResult MapWriteResult(AccountWriteResult result)
        {
                // Translate Application outcomes into HTTP semantics.
                return result.Status switch
                {
                        AccountWriteStatus.Succeeded =>
                                this.NoContent(),

                        AccountWriteStatus.Forbidden =>
                                this.Forbid(),

                        AccountWriteStatus.NotFound =>
                                this.NotFound(),

                        AccountWriteStatus.ValidationFailed =>
                                this.WriteProblem(
                                        status: StatusCodes.Status400BadRequest,
                                        title: "Account validation failed.",
                                        result: result),

                        AccountWriteStatus.Conflict =>
                                this.WriteProblem(
                                        status: StatusCodes.Status409Conflict,
                                        title: "Account operation conflicts with current state.",
                                        result: result),

                        AccountWriteStatus.LastFullyAuthorizedAccount =>
                                this.WriteProblem(
                                        status: StatusCodes.Status409Conflict,
                                        title: "The last fully authorized account must be preserved.",
                                        result: result),

                        _ => throw new InvalidOperationException(
                                message: "Unknown account operation status.")
                };
        }


        private IActionResult WriteProblem(
                int status,
                string title,
                AccountWriteResult result)
        {
                ProblemDetails problem = new()
                {
                        Status = status,
                        Title = title
                };

                // Expose controlled error codes, never internal exceptions.
                problem.Extensions["errorCodes"] =
                        result.ErrorCodes ?? Array.Empty<string>();

                ObjectResult response = new(problem)
                {
                        StatusCode = status
                };

                response.ContentTypes.Add("application/problem+json");

                return response;
        }
}
