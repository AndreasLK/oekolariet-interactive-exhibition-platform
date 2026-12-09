namespace ScreenServer.Domain.Exceptions;

/// <summary>
/// Thrown when an incoming or persisted UI bundle fails checksum or asset integrity verification.
/// </summary>
public sealed class PackageIntegrityException : Exception
{
        /// <summary>
        /// Initializes a new instance of <see cref="PackageIntegrityException"/> with a descriptive error message.
        /// </summary>
        /// <param name="message">The integrity validation failure reason.</param>
        public PackageIntegrityException(string message)
                : base(message: message)
        {
        }
}

