namespace ScreenManagerService.Domain.Exceptions;

/// <summary>
/// Raised when a requested <see cref="Entities.Screen"/> or <see cref="Entities.ScreenCommand"/> cannot be located.
/// </summary>
/// <remarks>
/// Maps missing aggregate or command lookups to a domain-level not-found exception independent of HTTP transport status codes.
/// </remarks>
public sealed class ScreenNotFoundException : DomainException
{
        /// <summary>
        /// Initializes a new instance of <see cref="ScreenNotFoundException"/> for a missing screen identifier.
        /// </summary>
        /// <param name="screenId">The identifier of the screen that does not exist.</param>
        public ScreenNotFoundException(Guid screenId)
                : base(message: $"Screen '{screenId}' was not found.")
        {
                // Formats a standard missing-screen message so callers only need to pass the missing ScreenId.
        }

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenNotFoundException"/> with a custom diagnostic message.
        /// </summary>
        /// <param name="message">The not-found description (for example, when a <see cref="Entities.ScreenCommand"/> lookup misses).</param>
        public ScreenNotFoundException(string message)
                : base(message: message)
        {
                // Overload supports non-screen lookups (such as command acknowledgment or MAC lookups) with custom context.
        }
}

