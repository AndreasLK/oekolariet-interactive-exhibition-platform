using EditorService.Api.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EditorService.Api.Controllers
{
        /// <summary>
        /// Base class for all Editor controllers.
        /// Requires authentication and applies resource authorization.
        /// </summary>
        [Authorize]
        [TypeFilter(typeof(GameResourceAuthorizationFilter))]
        public abstract class EditorControllerBase : ControllerBase
        {
                /// <summary>
                /// Gets the employee making the request.
                /// Used for CreatedBy, UpdatedBy and edit lock ownership.
                /// </summary>
                protected string ActorId
                {
                        get
                        {
                                // Use the immutable account identity.
                                string? subject = this.User.FindFirst("sub")?.Value;

                                // Fail closed rather than assigning an unknown identity.
                                if (!Guid.TryParse(subject, out Guid id)
                                        || id == Guid.Empty)
                                {
                                        throw new InvalidOperationException(
                                                message: "Authenticated account identity is missing.");
                                }

                                return id.ToString();
                        }
                }
        }
}
