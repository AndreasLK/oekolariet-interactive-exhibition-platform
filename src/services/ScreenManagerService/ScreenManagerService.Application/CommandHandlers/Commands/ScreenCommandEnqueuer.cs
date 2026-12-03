using System.Text.Json;
using Microsoft.Extensions.Options;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Application.Options;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Facade.Requests;

namespace ScreenManagerService.Application.CommandHandlers;

/// <summary>
/// Persists <see cref="ScreenCommand"/> entries to the SQL-backed off-LAN command queue.
/// </summary>
/// <remarks>
/// Extracted from <see cref="DispatchScreenRequestCommandHandler"/> as a focused concrete collaborator alongside
/// <see cref="ScreenDirectDispatcher"/> rather than keeping both delivery paths inside one method or introducing extra internal interfaces.
/// <para>
/// What we gain (Pros): Keeps <see cref="DispatchScreenRequestCommandHandler"/> shallow (within the max-3-nesting rule) and isolates queue serialization/TTL logic cleanly.
/// What we lose (Cons): Registered directly as a concrete scoped service rather than behind an interface.
/// </para>
/// </remarks>
public sealed class ScreenCommandEnqueuer
{
        /// <summary>Outcome label indicating the request was persisted to the SQL command queue for heartbeat delivery.</summary>
        private const string DELIVERED_QUEUED = "Queued";

        /// <summary>Repository for persisting fallback or queued <see cref="ScreenCommand"/> entries.</summary>
        private readonly IScreenCommandRepository _commandRepository;

        /// <summary>Configuration options providing default command TTL settings.</summary>
        private readonly IOptions<ScreenManagerOptions> _options;

        /// <summary>Clock abstraction for command expiration calculations.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenCommandEnqueuer"/>.
        /// </summary>
        /// <param name="commandRepository">Repository used to persist queued <see cref="ScreenCommand"/> records.</param>
        /// <param name="options">Configured <see cref="ScreenManagerOptions"/> supplying default command TTL.</param>
        /// <param name="timeProvider">Clock abstraction supplying UTC timestamps.</param>
        public ScreenCommandEnqueuer(
                IScreenCommandRepository commandRepository,
                IOptions<ScreenManagerOptions> options,
                TimeProvider timeProvider)
        {
                this._commandRepository = commandRepository;
                this._options = options;
                this._timeProvider = timeProvider;
        }

        /// <summary>
        /// Serializes optional headers, resolves command TTL, creates a <see cref="ScreenCommand"/>, and persists it to the queue.
        /// </summary>
        /// <param name="command">The dispatch request to enqueue.</param>
        /// <param name="commandId">Optional pre-allocated command identifier matching a prior direct-push <c>X-Command-Id</c> attempt.</param>
        /// <param name="cancellationToken">A token to cancel the database insert.</param>
        /// <returns>A <see cref="ForwardResultDto"/> with <c>DeliveredVia = "Queued"</c> and the assigned <c>CommandId</c>.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.DomainValidationException">Thrown when required command fields, command ID, or lengths violate domain invariants.</exception>
        public async Task<ForwardResultDto> EnqueueAsync(
                DispatchScreenRequest command,
                Guid? commandId = null,
                CancellationToken cancellationToken = default)
        {
                // Persist headers as JSON only when non-empty so empty dictionaries store NULL rather than "{}" in SQL.
                string? headersJson = command.Headers is { Count: > 0 }
                        ? JsonSerializer.Serialize(value: command.Headers)
                        : null;

                // Treat null or non-positive TTL overrides as "use host-configured DefaultCommandTtlSeconds";
                // ScreenCommand.Create applies a secondary DomainConstants fallback if host options are <= 0.
                int ttl = command.TtlSeconds is > 0
                        ? command.TtlSeconds.Value
                        : this._options.Value.DefaultCommandTtlSeconds;

                // Construct the domain entity (which validates required fields/lengths) and mark IsForced so urgent commands bypass busy gating.
                ScreenCommand entity = ScreenCommand.Create(
                        screenId: command.ScreenId,
                        commandType: command.CommandType,
                        httpMethod: command.HttpMethod,
                        targetPath: command.TargetPath,
                        payloadJson: command.PayloadJson,
                        headersJson: headersJson,
                        ttlSeconds: ttl,
                        utcNow: this._timeProvider.GetUtcNow(),
                        isForced: command.Force,
                        commandId: commandId);

                await this._commandRepository.AddAsync(command: entity, cancellationToken: cancellationToken);

                // Queued commands have not been executed by the screen yet, so UpstreamStatusCode and ResponseBody remain null until acknowledged.
                return new ForwardResultDto(
                        DeliveredVia: DELIVERED_QUEUED,
                        UpstreamStatusCode: null,
                        ResponseBody: null,
                        CommandId: entity.CommandId,
                        CommandStatus: entity.Status.ToString());
        }
}

