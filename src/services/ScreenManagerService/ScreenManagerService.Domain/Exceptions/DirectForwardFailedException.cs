namespace ScreenManagerService.Domain.Exceptions;

/// <summary>
/// Raised when <see cref="Enums.ForwardDeliveryMode.DirectOnly"/> request forwarding fails to reach or receive a valid response from the target screen.
/// </summary>
/// <remarks>
/// Only thrown under <see cref="Enums.ForwardDeliveryMode.DirectOnly"/>; under <see cref="Enums.ForwardDeliveryMode.DirectWithQueueFallback"/>, direct transport failures transparently degrade to creating a queued <see cref="Entities.ScreenCommand"/> instead.
/// </remarks>
public sealed class DirectForwardFailedException : DomainException
{
        /// <summary>
        /// Initializes a new instance of <see cref="DirectForwardFailedException"/>.
        /// </summary>
        /// <param name="message">Diagnostic details describing why direct HTTP forwarding to the screen failed.</param>
        public DirectForwardFailedException(string message)
                : base(message: message)
        {
                // Captures the downstream reachability or HTTP failure reason since DirectOnly forbids silent queue fallback.
        }
}

