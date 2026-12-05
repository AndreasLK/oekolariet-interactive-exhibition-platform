namespace ScreenServer.Application.CommandHandlers.ScreenManager;

using System.Text.Json;
using ScreenManagerService.Sdk.Models.Screens.Responses;
using ScreenServer.Application.Interfaces.CommandHandlers.ScreenManager;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Domain.Common;
using ScreenServer.Domain.Entities;
using ScreenServer.Domain.Exceptions;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Handles the Screen Manager <c>UpdateUi</c> command by validating, staging, and atomically deploying the bundle.
/// </summary>
public sealed class UpdateUiCommandHandler : IScreenCommandHandler
{
        /// <summary>
        /// Case-insensitive web JSON serializer options matching Screen Manager's camelCase payload format.
        /// </summary>
        private static readonly JsonSerializerOptions JSON_OPTIONS = new(defaults: JsonSerializerDefaults.Web);
        private readonly ILocalPackageStore _packageStore;

        /// <summary>
        /// Initializes a new instance of <see cref="UpdateUiCommandHandler"/>.
        /// </summary>
        /// <param name="packageStore">Local atomic package store.</param>
        public UpdateUiCommandHandler(ILocalPackageStore packageStore)
        {
                ArgumentNullException.ThrowIfNull(argument: packageStore);
                this._packageStore = packageStore;
        }

        /// <inheritdoc />
        public string CommandType => ScreenServerConstants.COMMAND_UPDATE_UI;

        /// <inheritdoc />
        public async Task<string> HandleAsync(
                ScreenCommandResponse command,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: command);

                // Throw PackageIntegrityException so ScreenCommandProcessor removes the CommandId and reports failure back to Screen Manager.
                if (string.IsNullOrWhiteSpace(value: command.PayloadJson))
                {
                        throw new PackageIntegrityException(message: "UpdateUi command requires PayloadJson.");
                }

                ScreenBundlePackage? package = JsonSerializer.Deserialize<ScreenBundlePackage>(
                        json: command.PayloadJson,
                        options: JSON_OPTIONS);

                if (package is null)
                {
                        throw new PackageIntegrityException(message: "UpdateUi PayloadJson could not be deserialized.");
                }

                // Honor command.IsForced so operator "Force Push" can interrupt an active guest session when required.
                DeployPackageResult result = await this._packageStore.DeployAsync(
                        package: package,
                        force: command.IsForced,
                        cancellationToken: cancellationToken);

                return result.Message;
        }
}

