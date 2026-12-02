namespace ScreenManagerService.Domain.Exceptions;

/// <summary>
/// Raised when caller input, value-object construction, or entity state transitions violate structural or domain validation rules.
/// </summary>
/// <remarks>
/// Thrown by domain factories and value objects such as <see cref="Entities.Screen.CreatePending"/>, <see cref="Entities.ScreenCommand.Create"/>, <see cref="ValueObjects.MacAddress.Parse"/>, and <see cref="ValueObjects.ScreenSpecs"/> before any persistence write occurs.
/// </remarks>
public sealed class DomainValidationException : DomainException
{
        /// <summary>
        /// Initializes a new instance of <see cref="DomainValidationException"/>.
        /// </summary>
        /// <param name="message">The validation failure message identifying the invalid field or invariant.</param>
        public DomainValidationException(string message)
                : base(message: message)
        {
                // Preserves the field-specific diagnostic message for upstream HTTP 400 ProblemDetails mapping.
        }
}

