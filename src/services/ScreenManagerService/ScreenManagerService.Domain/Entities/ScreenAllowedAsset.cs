using ScreenManagerService.Domain.Exceptions;

namespace ScreenManagerService.Domain.Entities;

/// <summary>
/// Represents an image asset in <c>ContentService</c> that a specific <see cref="Screen"/> is explicitly permitted to stream.
/// </summary>
/// <remarks>
/// Non-standard asset authorization: Maintains an explicit per-screen <c>(ScreenId, ImageId)</c> allowlist inside <c>ScreenManagerService</c> and proxies allowed image streams rather than giving screens direct <c>ContentService</c> credentials or trusting raw client-supplied image IDs.
/// Each dispatch that specifies an allowlist atomically replaces the screen's prior grants so stale image permissions do not accumulate across exhibition UI updates.
/// <para>What we gain (Pros): Least-privilege media isolation where a compromised kiosk can only fetch assets explicitly published to it, plus zero <c>ContentService</c> secrets stored on exhibition hardware. What we lose (Cons): Adds an extra persistence sync step during publish/dispatch and routes image bytes through <c>ScreenManagerService</c> as a proxy hop.</para>
/// </remarks>
public sealed class ScreenAllowedAsset
{
        /// <summary>
        /// Initializes an empty <see cref="ScreenAllowedAsset"/> instance for EF Core materialization.
        /// </summary>
        private ScreenAllowedAsset()
        {
                // Kept private so all new allowlist grants must pass Create's non-empty identifier guards.
        }

        /// <summary>Gets the target screen identifier forming the first half of the composite key.</summary>
        public Guid ScreenId { get; private set; }

        /// <summary>Gets the allowed <c>ContentService</c> image identifier forming the second half of the composite key.</summary>
        public Guid ImageId { get; private set; }

        /// <summary>Gets the UTC timestamp when this asset permission was granted to the screen.</summary>
        public DateTimeOffset GrantedAtUtc { get; private set; }

        /// <summary>
        /// Creates a new <see cref="ScreenAllowedAsset"/> permission entry linking a screen to a specific image asset.
        /// </summary>
        /// <param name="screenId">The non-empty identifier of the screen granted access to the image.</param>
        /// <param name="imageId">The non-empty <c>ContentService</c> image identifier.</param>
        /// <param name="utcNow">The current UTC timestamp when the permission was granted.</param>
        /// <returns>A newly initialized <see cref="ScreenAllowedAsset"/>.</returns>
        /// <exception cref="DomainValidationException">Thrown when either <paramref name="screenId"/> or <paramref name="imageId"/> is <see cref="Guid.Empty"/>.</exception>
        public static ScreenAllowedAsset Create(Guid screenId, Guid imageId, DateTimeOffset utcNow)
        {
                // Reject empty GUIDs immediately because (ScreenId, ImageId) forms the composite primary key in persistence.
                if (screenId == Guid.Empty)
                {
                        throw new DomainValidationException(message: "ScreenId is required for an allowed asset entry.");
                }

                if (imageId == Guid.Empty)
                {
                        throw new DomainValidationException(message: "ImageId is required for an allowed asset entry.");
                }

                return new ScreenAllowedAsset
                {
                        ScreenId = screenId,
                        ImageId = imageId,
                        GrantedAtUtc = utcNow
                };
        }

        /// <summary>
        /// Refreshes <see cref="GrantedAtUtc"/> when an active image continues to be referenced by a new dispatch.
        /// </summary>
        /// <param name="utcNow">The current UTC timestamp of the new dispatch.</param>
        public void RefreshGrant(DateTimeOffset utcNow)
        {
                // Updating the timestamp in place prevents composite-key (ScreenId, ImageId) collisions while extending the grace window.
                this.GrantedAtUtc = utcNow;
        }
}

