using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Interfaces.QueryHandlers;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Application.Models;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.Exceptions;

namespace ScreenManagerService.Application.QueryHandlers;

/// <summary>
/// Enforces per-screen asset allowlists and proxies image streams directly from ContentService.
/// </summary>
/// <remarks>
/// Non-standard allowlist-gated asset proxying: Instead of exposing ContentService directly to exhibition kiosks or
/// issuing signed SAS/presigned URLs, ScreenManagerService re-verifies screen approval and per-screen allowlists on every download
/// and streams bytes directly from ContentService via <see cref="IContentImageProxy"/>.
/// <para>
/// What we gain (Pros): Revoked screens lose image access immediately without waiting for token expiry, kiosks cannot enumerate arbitrary ContentService images, and zero local disk/memory caching is needed.
/// What we lose (Cons): Adds a proxy hop through ScreenManagerService for image binaries and requires dispatchers to keep each screen's allowlist populated via <c>AllowedImageIds</c>.
/// </para>
/// </remarks>
public sealed class StreamScreenAssetQueryHandler : IStreamScreenAssetQueryHandler
{
        /// <summary>Repository used to verify screen existence and live <see cref="ScreenRegistrationStatus.Approved"/> status.</summary>
        private readonly IScreenRepository _screenRepository;

        /// <summary>Repository used to check whether the target screen is authorized for the requested image ID.</summary>
        private readonly IScreenAllowedAssetRepository _allowedAssetRepository;

        /// <summary>Upstream ContentService proxy opening non-buffered image download streams.</summary>
        private readonly IContentImageProxy _contentImageProxy;

        /// <summary>
        /// Initializes a new instance of <see cref="StreamScreenAssetQueryHandler"/>.
        /// </summary>
        /// <param name="screenRepository">Repository for loading the requesting <see cref="Screen"/>.</param>
        /// <param name="allowedAssetRepository">Repository for checking per-screen image allowlist entries.</param>
        /// <param name="contentImageProxy">Proxy client for streaming image content from ContentService.</param>
        public StreamScreenAssetQueryHandler(
                IScreenRepository screenRepository,
                IScreenAllowedAssetRepository allowedAssetRepository,
                IContentImageProxy contentImageProxy)
        {
                this._screenRepository = screenRepository;
                this._allowedAssetRepository = allowedAssetRepository;
                this._contentImageProxy = contentImageProxy;
        }

        /// <summary>
        /// Validates screen registration status and allowlist membership, then opens a live image stream from ContentService.
        /// </summary>
        /// <remarks>
        /// Orchestration flow:
        /// 1. Reject <see cref="Guid.Empty"/> <paramref name="imageId"/> values before querying persistence.
        /// 2. Load the requesting <see cref="Screen"/> (throws <see cref="ScreenNotFoundException"/> if missing).
        /// 3. Re-verify <see cref="Screen.RegistrationStatus"/> is <see cref="ScreenRegistrationStatus.Approved"/> so revoked devices fail immediately.
        /// 4. Check <see cref="IScreenAllowedAssetRepository.IsAllowedAsync"/> for the <c>(screenId, imageId)</c> pair (throws <see cref="ScreenAssetNotAllowedException"/> if absent).
        /// 5. Open and return the disposable <see cref="ProxiedImageStream"/> from <see cref="IContentImageProxy.OpenImageStreamAsync"/>.
        /// </remarks>
        /// <param name="screenId">The authenticated screen identifier requesting the asset.</param>
        /// <param name="imageId">The ContentService image identifier to stream.</param>
        /// <param name="cancellationToken">A token to cancel database or upstream HTTP operations.</param>
        /// <returns>A disposable <see cref="ProxiedImageStream"/> whose ownership transfers to the caller/HTTP response.</returns>
        /// <exception cref="DomainValidationException">Thrown when <paramref name="imageId"/> is <see cref="Guid.Empty"/>.</exception>
        /// <exception cref="ScreenNotFoundException">Thrown when no screen exists with <paramref name="screenId"/>.</exception>
        /// <exception cref="ScreenNotApprovedException">Thrown when the screen exists but is <c>Pending</c> or <c>Revoked</c>.</exception>
        /// <exception cref="ScreenAssetNotAllowedException">Thrown when <paramref name="imageId"/> is not in the screen's active allowlist.</exception>
        public async Task<ProxiedImageStream> HandleAsync(
                Guid screenId,
                Guid imageId,
                CancellationToken cancellationToken = default)
        {
                // Fail fast on empty image IDs to avoid unnecessary database round-trips.
                if (imageId == Guid.Empty)
                {
                        throw new DomainValidationException(message: "ImageId must not be empty.");
                }

                // Load the screen entity so we can enforce both existence and live approval status.
                Screen screen = await this._screenRepository.FindByIdAsync(screenId: screenId, cancellationToken: cancellationToken)
                        ?? throw new ScreenNotFoundException(screenId: screenId);

                // Re-check approval status BEFORE checking the allowlist so revoked screens fail immediately
                // with ScreenNotApprovedException even if stale allowlist rows exist in SQL.
                if (screen.RegistrationStatus != ScreenRegistrationStatus.Approved)
                {
                        throw new ScreenNotApprovedException(screenId: screenId);
                }

                // Verify the requested image was explicitly granted to this screen during dispatch.
                bool isAllowed = await this._allowedAssetRepository.IsAllowedAsync(
                        screenId: screenId,
                        imageId: imageId,
                        cancellationToken: cancellationToken);

                if (!isAllowed)
                {
                        throw new ScreenAssetNotAllowedException(screenId: screenId, imageId: imageId);
                }

                // Open the live upstream stream; caller is responsible for disposing ProxiedImageStream when streaming finishes.
                return await this._contentImageProxy.OpenImageStreamAsync(
                        imageId: imageId,
                        cancellationToken: cancellationToken);
        }
}

