namespace ScreenManagerService.Domain.Enums;

/// <summary>
/// Represents the delivery and execution lifecycle of a queued <see cref="Entities.ScreenCommand"/>.
/// </summary>
/// <remarks>
/// Non-standard command queueing: Models an explicit lease-and-acknowledgment state machine persisted in SQL Server rather than delegating delivery states to an external message broker (such as RabbitMQ or Azure Service Bus).
/// <para>What we gain (Pros): Atomic SQL-transactional command claiming alongside heartbeat state updates, priority ordering (<see cref="Entities.ScreenCommand.IsForced"/>), and zero external broker infrastructure to operate at the exhibition venue. What we lose (Cons): Delivery latency is bounded by the screen's heartbeat polling interval and requires explicit lease-timeout re-dispatch and TTL expiration tracking.</para>
/// </remarks>
public enum ScreenCommandStatus
{
        /// <summary>
        /// Initial state after creation; the command is queued and awaiting pickup on the screen's next eligible heartbeat.
        /// </summary>
        Pending = 0,

        /// <summary>
        /// Command has been handed to the screen in a heartbeat response and awaits explicit acknowledgment;
        /// may be re-dispatched if the dispatch lease expires before acknowledgment arrives.
        /// </summary>
        Dispatched = 1,

        /// <summary>
        /// Terminal success state indicating the screen reported successful execution of the command.
        /// </summary>
        Acknowledged = 2,

        /// <summary>
        /// Terminal failure state indicating the screen executed or attempted the command and reported an error.
        /// </summary>
        Failed = 3,

        /// <summary>
        /// Terminal timeout state indicating the command exceeded <see cref="Entities.ScreenCommand.ExpiresAtUtc"/> before acknowledgment.
        /// Dispatch queries filter on <c>ExpiresAtUtc &gt; utcNow</c> so expired commands are never leased even without a separate expiration sweep.
        /// </summary>
        Expired = 4
}

