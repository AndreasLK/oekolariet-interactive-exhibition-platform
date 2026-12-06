using Microsoft.AspNetCore.Authorization;

namespace HighscoreService.Hub.Api.Authentication
{
        /// <summary>
        /// Authorization requirement governing EditorService-facing Hub endpoints, with an optional
        /// warning-logged fallback when auth has not yet been wired by callers.
        /// </summary>
        /// <param name="allowScreenOrAnyUser">Whether approved screens and general users are permitted.</param>
        /// <param name="requireDeletePrivilege">Whether delete privileges (Admin, Staff, or InternalService) are required.</param>
        public sealed class EditorServiceAccessRequirement(
                bool allowScreenOrAnyUser,
                bool requireDeletePrivilege) : IAuthorizationRequirement
        {
                /// <summary>
                /// Gets a value indicating whether any authenticated user or approved screen may access the endpoint.
                /// </summary>
                public bool AllowScreenOrAnyUser { get; } = allowScreenOrAnyUser;

                /// <summary>
                /// Gets a value indicating whether delete privileges are required when authenticated.
                /// </summary>
                public bool RequireDeletePrivilege { get; } = requireDeletePrivilege;
        }
}

