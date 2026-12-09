using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace HighscoreService.Hub.Api.Authentication
{
        /// <summary>
        /// Evaluates <see cref="EditorServiceAccessRequirement"/> for internal service keys, user JWTs,
        /// approved screens, and temporary unauthenticated fallback with loud security warnings.
        /// </summary>
        /// <remarks>
        /// NON-STANDARD DECISION: When <c>InternalServiceAuth:AllowUnauthenticatedEditorFallback</c> is enabled,
        /// requests with NO <c>Authorization</c> or <c>X-Internal-Api-Key</c> header succeed with a <c>LogWarning</c>
        /// so <c>EditorService</c> stays unblocked before login/keys exist, while invalid credentials still fail with 401.
        /// </remarks>
        public sealed class EditorServiceAccessHandler(
                IOptionsMonitor<InternalServiceAuthOptions> options,
                IHttpContextAccessor httpContextAccessor,
                ILogger<EditorServiceAccessHandler> logger) : AuthorizationHandler<EditorServiceAccessRequirement>
        {
                private readonly IOptionsMonitor<InternalServiceAuthOptions> _options = options;
                private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;
                private readonly ILogger<EditorServiceAccessHandler> _logger = logger;

                /// <inheritdoc />
                protected override Task HandleRequirementAsync(
                        AuthorizationHandlerContext context,
                        EditorServiceAccessRequirement requirement)
                {
                        if (context.User.Identity?.IsAuthenticated == true)
                        {
                                if (IsAuthorizedPrincipal(user: context.User, requirement: requirement))
                                {
                                        context.Succeed(requirement: requirement);
                                }

                                return Task.CompletedTask;
                        }

                        HttpContext? httpContext = this._httpContextAccessor.HttpContext;
                        if (httpContext is null || HasExplicitCredentials(request: httpContext.Request))
                        {
                                // Reject invalid or failed credential attempts even when unauthenticated fallback is enabled.
                                return Task.CompletedTask;
                        }

#warning TEMPORARY STAGING BYPASS: Remove InternalServiceAuth:AllowUnauthenticatedEditorFallback before production release!
                        if (!this._options.CurrentValue.AllowUnauthenticatedEditorFallback)
                        {
                                return Task.CompletedTask;
                        }

                        this._logger.LogWarning(
                                message: "SECURITY WARNING: Allowing unauthenticated request to {Method} {Path} because {Section}:{Flag} is enabled.",
                                httpContext.Request.Method,
                                httpContext.Request.Path,
                                InternalServiceAuthOptions.SECTION_NAME,
                                nameof(InternalServiceAuthOptions.AllowUnauthenticatedEditorFallback));

                        context.Succeed(requirement: requirement);
                        return Task.CompletedTask;
                }

                private static bool HasExplicitCredentials(HttpRequest request)
                {
                        return request.Headers.ContainsKey(key: "Authorization")
                                || request.Headers.ContainsKey(key: InternalApiKeyAuthenticationHandler.HEADER_NAME);
                }

                private static bool IsAuthorizedPrincipal(
                        ClaimsPrincipal user,
                        EditorServiceAccessRequirement requirement)
                {
                        if (user.IsInRole(role: InternalApiKeyAuthenticationHandler.INTERNAL_SERVICE_ROLE)
                                || user.IsInRole(role: "Admin")
                                || user.IsInRole(role: "Administrator")
                                || HasDeleteOrManageClaim(user: user))
                        {
                                return true;
                        }

                        if (requirement.RequireDeletePrivilege)
                        {
                                // Allow Staff (who hold DeleteGame in AuthService) to delete game highscores, but block LimitedStaff.
                                return user.IsInRole(role: "Staff");
                        }

                        return requirement.AllowScreenOrAnyUser;
                }

                private static bool HasDeleteOrManageClaim(ClaimsPrincipal user)
                {
                        return user.Claims.Any(predicate: claim =>
                                string.Equals(a: claim.Type, b: "permission", comparisonType: StringComparison.Ordinal)
                                && (string.Equals(a: claim.Value, b: "DeleteGame", comparisonType: StringComparison.Ordinal)
                                        || string.Equals(a: claim.Value, b: "ManageAccounts", comparisonType: StringComparison.Ordinal)));
                }
        }
}

