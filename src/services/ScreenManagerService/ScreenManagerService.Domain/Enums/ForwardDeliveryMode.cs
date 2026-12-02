namespace ScreenManagerService.Domain.Enums;

/// <summary>
/// Controls how forwarded requests are delivered to a target exhibition screen.
/// </summary>
/// <remarks>
/// Non-standard command delivery routing: Supports hybrid direct HTTP forwarding with automatic fallback to a SQL-backed heartbeat queue (<see cref="DirectWithQueueFallback"/>) instead of requiring persistent bidirectional WebSocket/SignalR connections or always queueing every request.
/// <para>What we gain (Pros): Sub-second responsiveness for LAN-reachable kiosks while gracefully handling NAT/firewall-isolated screens and busy child sessions without dropping requests. What we lose (Cons): Callers must handle both synchronous HTTP proxy responses and asynchronous queued <see cref="Entities.ScreenCommand"/> results depending on reachability and screen readiness.</para>
/// </remarks>
public enum ForwardDeliveryMode
{
        /// <summary>
        /// Attempts direct HTTP delivery when the screen exposes a reachable URL and can accept changes,
        /// automatically falling back to creating a queued <see cref="Entities.ScreenCommand"/> on failure, timeout, missing URL, or busy state.
        /// </summary>
        DirectWithQueueFallback = 0,

        /// <summary>
        /// Attempts direct HTTP delivery only and fails with <see cref="Exceptions.DirectForwardFailedException"/>
        /// (or <see cref="Exceptions.ScreenBusyException"/> when non-forced and busy) if immediate delivery cannot complete.
        /// </summary>
        DirectOnly = 1,

        /// <summary>
        /// Skips direct HTTP delivery entirely and immediately enqueues a <see cref="Entities.ScreenCommand"/>
        /// for pickup on the screen's next heartbeat poll.
        /// </summary>
        QueueOnly = 2
}

