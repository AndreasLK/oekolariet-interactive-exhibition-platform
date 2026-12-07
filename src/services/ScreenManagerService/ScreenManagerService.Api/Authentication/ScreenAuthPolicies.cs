using System.Security.Claims;

namespace ScreenManagerService.Api.Authentication;

/// <summary>
/// Centralizes authorization policy names, claim constants, and principal predicates for <c>ScreenManagerService</c>.
/// </summary>
public static class ScreenAuthPolicies
{
        /// <summary>
        /// Authorization policy name required by administrative screen lifecycle, security, and internal lookup endpoints.
        /// </summary>
        public const string POLICY_ADMIN = "ScreenManagerAdmin";

        /// <summary>
        /// Authorization policy name allowing exhibition staff with <c>PublishGame</c> (as well as administrators)
        /// to list screens, publish UI updates, and poll command delivery status.
        /// </summary>
        public const string POLICY_PUBLISH = "ScreenManagerPublish";

        /// <summary>
        /// Authorization policy name restricting screen-facing endpoints (heartbeat, command ack, asset streaming)
        /// exclusively to the <see cref="ScreenTokenAuthenticationHandler.SCHEME_NAME"/> scheme and <c>Screen</c> role.
        /// </summary>
        public const string POLICY_SCREEN_ONLY = "ScreenManagerScreenOnly";

        /// <summary>
        /// JWT claim type carrying fine-grained permission values issued by <c>AuthService</c>.
        /// </summary>
        public const string PERMISSION_CLAIM_TYPE = "permission";

        /// <summary>
        /// JWT claim type carrying the user's role profile issued by <c>AuthService</c>.
        /// </summary>
        public const string ROLE_CLAIM_TYPE = "role";

        /// <summary>
        /// JWT claim type carrying the user's display name issued by <c>AuthService</c>.
        /// </summary>
        public const string NAME_CLAIM_TYPE = "name";

        /// <summary>
        /// Primary administrator role profile name issued by <c>AuthService</c>.
        /// </summary>
        public const string ROLE_ADMINISTRATOR = "Administrator";

        /// <summary>
        /// Legacy administrator role alias retained for backwards compatibility with older tokens and tests.
        /// </summary>
        public const string ROLE_LEGACY_ADMIN = "Admin";

        /// <summary>
        /// Role assigned to authenticated exhibition kiosk screens.
        /// </summary>
        public const string ROLE_SCREEN = "Screen";

        /// <summary>
        /// Permission claim granting account administration privileges.
        /// </summary>
        public const string PERMISSION_MANAGE_ACCOUNTS = "ManageAccounts";

        /// <summary>
        /// Permission claim granting role/permission administration privileges.
        /// </summary>
        public const string PERMISSION_MANAGE_PERMISSIONS = "ManagePermissions";

        /// <summary>
        /// Permission claim granting game publishing access to exhibition screens.
        /// </summary>
        public const string PERMISSION_PUBLISH_GAME = "PublishGame";

        /// <summary>
        /// Evaluates whether an authenticated <see cref="ClaimsPrincipal"/> holds full screen-administration privileges.
        /// </summary>
        /// <param name="user">The authenticated user principal.</param>
        /// <returns><see langword="true"/> if the user is an administrator or holds management permissions; otherwise, <see langword="false"/>.</returns>
        public static bool IsAdmin(ClaimsPrincipal user)
        {
                // Intentionally exclude DeleteGame so regular Staff cannot approve/revoke screens or rotate screen secrets.
                // Check both RoleClaimType ("role") and ClaimTypes.Role so AuthService JWTs and legacy/test JWTs both match.
                return user.IsInRole(role: ROLE_ADMINISTRATOR)
                        || user.IsInRole(role: ROLE_LEGACY_ADMIN)
                        || user.HasClaim(type: ClaimTypes.Role, value: ROLE_ADMINISTRATOR)
                        || user.HasClaim(type: ClaimTypes.Role, value: ROLE_LEGACY_ADMIN)
                        || user.HasClaim(type: PERMISSION_CLAIM_TYPE, value: PERMISSION_MANAGE_ACCOUNTS)
                        || user.HasClaim(type: PERMISSION_CLAIM_TYPE, value: PERMISSION_MANAGE_PERMISSIONS);
        }

        /// <summary>
        /// Evaluates whether an authenticated <see cref="ClaimsPrincipal"/> is permitted to view screens and publish UI updates.
        /// </summary>
        /// <param name="user">The authenticated user principal.</param>
        /// <returns><see langword="true"/> if the user holds <c>PublishGame</c> or administrative privileges; otherwise, <see langword="false"/>.</returns>
        public static bool CanPublish(ClaimsPrincipal user)
        {
                // Grant publish access to administrators and staff carrying the AuthService PublishGame permission claim.
                return IsAdmin(user: user)
                        || user.HasClaim(type: PERMISSION_CLAIM_TYPE, value: PERMISSION_PUBLISH_GAME);
        }
}

