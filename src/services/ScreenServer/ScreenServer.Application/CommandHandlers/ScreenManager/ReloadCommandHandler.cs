namespace ScreenServer.Application.CommandHandlers.ScreenManager;

using ScreenManagerService.Sdk.Models.Screens.Responses;
using ScreenServer.Application.Interfaces.CommandHandlers.ScreenManager;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Domain.Common;

/// <summary>
/// Handles the Screen Manager <c>Reload</c> command by reloading and re-verifying the active package from disk.
/// </summary>
public sealed class ReloadCommandHandler : IScreenCommandHandler
{
        private readonly ILocalPackageStore _packageStore;

        /// <summary>
        /// Initializes a new instance of <see cref="ReloadCommandHandler"/>.
        /// </summary>
        /// <param name="packageStore">Local atomic package store.</param>
        public ReloadCommandHandler(ILocalPackageStore packageStore)
        {
                ArgumentNullException.ThrowIfNull(argument: packageStore);
                this._packageStore = packageStore;
        }

        /// <inheritdoc />
        public string CommandType => ScreenServerConstants.COMMAND_RELOAD;

        /// <inheritdoc />
        public async Task<string> HandleAsync(
                ScreenCommandResponse command,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: command);

                // Re-read and re-verify the active pointer and bundle from disk to recover from external edits or clear stale in-memory state.
                await this._packageStore.InitializeFromDiskAsync(cancellationToken: cancellationToken);
                return "Reloaded active package from local disk.";
        }
}

