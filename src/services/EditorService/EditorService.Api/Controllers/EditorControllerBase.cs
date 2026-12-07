using EditorService.Api.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EditorService.Api.Controllers
{
        [Authorize]
        [TypeFilter(typeof(GameResourceAuthorizationFilter))]
        public abstract class EditorControllerBase : ControllerBase
        {
                protected string ActorId
                {
                        get
                        {
                                // Use the immutable account identity.
                                string? subject = this.User.FindFirst("sub")?.Value;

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
