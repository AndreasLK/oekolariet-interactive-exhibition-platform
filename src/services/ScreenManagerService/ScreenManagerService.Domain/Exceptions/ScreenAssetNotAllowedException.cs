namespace ScreenManagerService.Domain.Exceptions;

/// <summary>
/// Raised when an approved screen attempts to stream an image asset that is absent from its active <see cref="Entities.ScreenAllowedAsset"/> allowlist.
/// </summary>
/// <remarks>
/// Enforces fail-closed asset isolation between exhibition screens so a kiosk cannot enumerate or download arbitrary <c>ContentService</c> media not explicitly granted to it.
/// </remarks>
public sealed class ScreenAssetNotAllowedException : DomainException
{
        /// <summary>
        /// Initializes a new instance of <see cref="ScreenAssetNotAllowedException"/>.
        /// </summary>
        /// <param name="screenId">The requesting screen identifier.</param>
        /// <param name="imageId">The unauthorized <c>ContentService</c> image identifier.</param>
        public ScreenAssetNotAllowedException(Guid screenId, Guid imageId)
                : base(message: $"Screen '{screenId}' is not authorized to access asset '{imageId}'.")
        {
                // Embed both identifiers in the exception message to simplify audit logging of denied asset proxy requests.
        }
}

