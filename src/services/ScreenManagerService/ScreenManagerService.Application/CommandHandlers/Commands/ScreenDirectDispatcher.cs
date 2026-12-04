using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Models;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.Exceptions;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Facade.Requests;

namespace ScreenManagerService.Application.CommandHandlers;

/// <summary>
/// Attempts immediate HTTP forwarding to LAN-reachable screens and enforces <see cref="ForwardDeliveryMode.DirectOnly"/> failures.
/// </summary>
/// <remarks>
/// Extracted alongside <see cref="ScreenCommandEnqueuer"/> as a focused concrete collaborator of
/// <see cref="DispatchScreenRequestCommandHandler"/> to keep direct-push and fallback policy isolated and shallow.
/// <para>
/// What we gain (Pros): Avoids writing a <see cref="ScreenCommand"/> row when LAN delivery succeeds immediately, while still attaching a per-attempt <c>X-Command-Id</c> header for screen-side deduplication.
/// What we lose (Cons): Registered directly as a concrete scoped collaborator without a separate interface, and caller-level HTTP retries generate a fresh <c>X-Command-Id</c> each attempt.
/// </para>
/// </remarks>
public sealed class ScreenDirectDispatcher
{
        /// <summary>Outcome label indicating the request was delivered immediately via direct HTTP forwarding.</summary>
        private const string DELIVERED_DIRECT = "Direct";

        /// <summary>HTTP forwarding client used to push direct requests to LAN-reachable screens.</summary>
        private readonly IScreenRequestForwarder _requestForwarder;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenDirectDispatcher"/>.
        /// </summary>
        /// <param name="requestForwarder">Forwarder used for direct HTTP delivery to LAN-reachable screens.</param>
        public ScreenDirectDispatcher(IScreenRequestForwarder requestForwarder)
        {
                this._requestForwarder = requestForwarder;
        }

        /// <summary>
        /// Attempts a direct HTTP push to <see cref="Screen.ReachableBaseUrl"/>, throwing on <see cref="ForwardDeliveryMode.DirectOnly"/>
        /// failures or returning <see langword="null"/> when queue fallback is permitted.
        /// </summary>
        /// <param name="screen">The approved target screen entity.</param>
        /// <param name="command">The dispatch request to forward.</param>
        /// <param name="mode">The resolved delivery mode controlling whether failure throws or permits fallback.</param>
        /// <param name="commandId">Optional pre-allocated correlation identifier sent in <c>X-Command-Id</c> so queued fallbacks share the same key.</param>
        /// <param name="cancellationToken">A token to cancel the outbound HTTP call.</param>
        /// <returns>A direct <see cref="ForwardResultDto"/> on success, or <see langword="null"/> when fallback to the queue should occur.</returns>
        /// <exception cref="DomainValidationException">Thrown when <paramref name="commandId"/> is <see cref="Guid.Empty"/>.</exception>
        /// <exception cref="DirectForwardFailedException">Thrown when <paramref name="mode"/> is <see cref="ForwardDeliveryMode.DirectOnly"/> and the screen is unreachable or the push fails.</exception>
        public async Task<ForwardResultDto?> TryForwardAsync(
                Screen screen,
                DispatchScreenRequest command,
                ForwardDeliveryMode mode,
                Guid? commandId = null,
                CancellationToken cancellationToken = default)
        {
                if (commandId == Guid.Empty)
                {
                        throw new DomainValidationException(message: "CommandId cannot be empty when explicitly provided.");
                }

                // Screens behind NAT or enrolled without a direct listener omit ReachableBaseUrl; handle identically to push failure.
                if (string.IsNullOrWhiteSpace(value: screen.ReachableBaseUrl))
                {
                        return ThrowOrReturnFallback(
                                mode: mode,
                                failureReason: $"Screen '{screen.ScreenId}' has no ReachableBaseUrl.");
                }

                // Reuse the caller-supplied commandId (or mint a fresh one) for X-Command-Id so a 5s timeout fallback
                // enqueues the exact same CommandId for screen-side deduplication.
                Guid effectiveCommandId = commandId ?? Guid.NewGuid();
                ForwardHttpResult directResult = await this._requestForwarder.ForwardAsync(
                        reachableBaseUrl: screen.ReachableBaseUrl,
                        httpMethod: command.HttpMethod,
                        targetPath: command.TargetPath,
                        payloadJson: command.PayloadJson,
                        headers: command.Headers,
                        idempotencyCommandId: effectiveCommandId,
                        cancellationToken: cancellationToken);

                if (directResult.Succeeded)
                {
                        // Direct delivery succeeded immediately; no persistent ScreenCommand row is needed.
                        return new ForwardResultDto(
                                DeliveredVia: DELIVERED_DIRECT,
                                UpstreamStatusCode: directResult.StatusCode,
                                ResponseBody: directResult.ResponseBody,
                                CommandId: null,
                                CommandStatus: null);
                }

                // Direct attempt failed (timeout, SSRF block, network error, or non-2xx); fail or signal queue fallback based on delivery mode.
                return ThrowOrReturnFallback(
                        mode: mode,
                        failureReason: directResult.FailureReason ?? "Direct HTTP forwarding failed.");
        }

        /// <summary>
        /// Throws <see cref="DirectForwardFailedException"/> for <see cref="ForwardDeliveryMode.DirectOnly"/> or returns <see langword="null"/> for queue fallback.
        /// </summary>
        /// <param name="mode">The active delivery mode.</param>
        /// <param name="failureReason">Diagnostic reason describing why direct delivery could not complete.</param>
        /// <returns><see langword="null"/> when queue fallback is permitted.</returns>
        private static ForwardResultDto? ThrowOrReturnFallback(
                ForwardDeliveryMode mode,
                string failureReason)
        {
                if (mode == ForwardDeliveryMode.DirectOnly)
                {
                        throw new DirectForwardFailedException(message: failureReason);
                }

                return null;
        }
}

