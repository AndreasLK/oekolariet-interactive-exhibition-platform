namespace ScreenManagerService.Domain.Exceptions;

/// <summary>
/// Abstract base exception for all domain invariant, authorization, and business rule violations in <c>ScreenManagerService</c>.
/// </summary>
/// <remarks>
/// Centralizes domain error typing so API exception handlers can distinguish expected business-rule rejections from unexpected infrastructure failures without inspecting raw exception messages.
/// </remarks>
public abstract class DomainException : Exception
{
        /// <summary>
        /// Initializes a new instance of <see cref="DomainException"/> with an explicit error description.
        /// </summary>
        /// <param name="message">A human-readable description of the violated domain rule or invariant.</param>
        protected DomainException(string message)
                : base(message: message)
        {
                // Constructor is protected so callers must raise a specific semantic subclass rather than a generic DomainException.
        }
}

