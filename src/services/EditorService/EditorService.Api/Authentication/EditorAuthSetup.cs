using AuthService.AspNetCore;
using EditorService.Application.Authorization;

namespace EditorService.Api.Authentication;

// Reuses shared JWT authentication and registers Editor-specific policies.
public static class EditorAuthSetup
{
        public const string POLICY_CREATE_GAME = EditorPermissionNames.CREATE_GAME;
        public const string POLICY_EDIT_DRAFT = "EditDraft";
        public const string POLICY_ACQUIRE_LOCK = "AcquireGameLock";
        public const string POLICY_RENEW_LOCK = "RenewGameLock";
        public const string POLICY_RELEASE_LOCK = "ReleaseGameLock";
        public const string POLICY_PUBLISH_GAME = EditorPermissionNames.PUBLISH_GAME;
        public const string POLICY_DELETE_GAME = EditorPermissionNames.DELETE_GAME;


        public static IServiceCollection AddEditorAuthentication(
                this IServiceCollection services,
                IConfiguration configuration)
        {
                // Delegate JWT validation to the shared server library.
                services.AddAuthServiceJwtBearer(
                        configuration: configuration);

                RegisterPolicies(services: services);

                return services;
        }


        private static void RegisterPolicies(
                IServiceCollection services)
        {
                // Authorize effective permissions, not role names.
                // Resource-specific ownership is checked separately.
                services.AddAuthorizationBuilder()

                        .AddPolicy(
                                name: POLICY_CREATE_GAME,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.CREATE_GAME))

                        .AddPolicy(
                                name: POLICY_EDIT_DRAFT,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.EDIT_OWN_DRAFT,
                                                EditorPermissionNames.EDIT_ANY_DRAFT))

                        // Editing, publishing and deletion all require an edit lock.
                        .AddPolicy(
                                name: POLICY_ACQUIRE_LOCK,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.EDIT_OWN_DRAFT,
                                                EditorPermissionNames.EDIT_ANY_DRAFT,
                                                EditorPermissionNames.PUBLISH_GAME,
                                                EditorPermissionNames.DELETE_GAME))

                        .AddPolicy(
                                name: POLICY_RENEW_LOCK,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.EDIT_OWN_DRAFT,
                                                EditorPermissionNames.EDIT_ANY_DRAFT,
                                                EditorPermissionNames.PUBLISH_GAME,
                                                EditorPermissionNames.DELETE_GAME))

                        // Allow users to release their own locks after permission removal.
                        // Lock ownership is enforced by resource authorization.
                        .AddPolicy(
                                name: POLICY_RELEASE_LOCK,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser())

                        .AddPolicy(
                                name: POLICY_PUBLISH_GAME,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.PUBLISH_GAME))

                        .AddPolicy(
                                name: POLICY_DELETE_GAME,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.DELETE_GAME));
        }
}
