using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace AuthService.API.Contracts.Accounts;

public sealed record CreateAccountRequest(
        [Required] string Username,
        [Required] string Password,
        [Required] string Role);

public sealed record UpdateAccountRequest(
        [Required] string Username,
        [Required] string Role,
        [Required] bool? IsActive);

public sealed record ChangeAccountPermissionRequest(
        [property: JsonRequired] bool? IsAllowed);

public sealed record ResetAccountPasswordRequest(
        [Required] string NewPassword);
