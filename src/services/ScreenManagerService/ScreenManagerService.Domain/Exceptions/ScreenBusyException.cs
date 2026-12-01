namespace ScreenManagerService.Domain.Exceptions;

/// <summary>
/// Raised when a <see cref="Enums.ForwardDeliveryMode.DirectOnly"/> non-forced request targets a screen
/// that has reported <see cref="Entities.Screen.CanAcceptChanges"/> as <see langword="false"/>.
/// </summary>
/// <remarks>
/// Protects active child visitor sessions from immediate interruption when <see cref="Enums.ForwardDeliveryMode.DirectOnly"/> disallows deferring the request into the command queue.
/// </remarks>
public sealed class ScreenBusyException : DomainException
{
        /// <summary>
        /// Initializes a new instance of <see cref="ScreenBusyException"/>.
        /// </summary>
        /// <param name="screenId">The identifier of the screen that is currently busy with an active session.</param>
        public ScreenBusyException(Guid screenId)
                : base(message: $"Screen '{screenId}' is currently busy and cannot accept non-forced changes.")
        {
                // Signals callers that either retry after the visitor finishes or an explicit force override is required.
        }
}

