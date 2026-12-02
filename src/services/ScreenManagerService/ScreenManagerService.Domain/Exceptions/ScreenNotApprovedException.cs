namespace ScreenManagerService.Domain.Exceptions;

/// <summary>
/// Raised when an operation requires <see cref="Enums.ScreenRegistrationStatus.Approved"/>, but the target screen is still <see cref="Enums.ScreenRegistrationStatus.Pending"/> or has been <see cref="Enums.ScreenRegistrationStatus.Revoked"/>.
/// </summary>
/// <remarks>
/// Enforces the trust boundary separating self-enrollment from operational capabilities such as heartbeats, command forwarding, and proxied asset streaming.
/// </remarks>
public sealed class ScreenNotApprovedException : DomainException
{
        /// <summary>
        /// Initializes a new instance of <see cref="ScreenNotApprovedException"/>.
        /// </summary>
        /// <param name="screenId">The identifier of the unapproved or revoked screen.</param>
        public ScreenNotApprovedException(Guid screenId)
                : base(message: $"Screen '{screenId}' is not approved.")
        {
                // Deliberately avoids exposing whether the screen is Pending vs. Revoked in the error text.
        }
}

