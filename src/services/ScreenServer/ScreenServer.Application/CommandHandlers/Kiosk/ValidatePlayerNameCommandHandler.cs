namespace ScreenServer.Application.CommandHandlers.Kiosk;

using ScreenServer.Application.Common;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Interfaces.Services;
using ScreenServer.Application.Services;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Handles the <c>ValidatePlayerName</c> kiosk command by checking whether the entered name matches the
/// official Danish list of approved first names before allowing a round to start.
/// </summary>
public sealed class ValidatePlayerNameCommandHandler : IKioskCommandHandler
{
        private const string COMMAND_NAME = "ValidatePlayerName";
        private const string PAYLOAD_PLAYER_NAME = "playerName";
        private const string STATE_PLAYER_NAME = "playerName";
        private const string STATE_IS_PLAYER_NAME_VALID = "isPlayerNameValid";
        private const string STATE_PLAYER_NAME_ERROR = "playerNameError";
        private const string EMPTY_NAME_ERROR = "Indtast venligst dit fornavn.";
        private const string UNAPPROVED_NAME_ERROR = "Navnet er ikke godkendt. Brug et rigtigt fornavn.";
        private const char MASK_CHARACTER = '*';

        private readonly IApprovedPlayerNameValidator _approvedNameValidator;
        private readonly PlayerNameSanitizer _nameSanitizer;
        private readonly IHubConnectivityState _connectivityState;

        /// <summary>
        /// Initializes a new instance of <see cref="ValidatePlayerNameCommandHandler"/>.
        /// </summary>
        /// <param name="approvedNameValidator">Allowlist validator for approved Danish first names.</param>
        /// <param name="nameSanitizer">Sanitizer used to enforce blocked-word and length safeguards.</param>
        /// <param name="connectivityState">Live Hub connectivity state reported on host command responses.</param>
        public ValidatePlayerNameCommandHandler(
                IApprovedPlayerNameValidator approvedNameValidator,
                PlayerNameSanitizer nameSanitizer,
                IHubConnectivityState connectivityState)
        {
                ArgumentNullException.ThrowIfNull(argument: approvedNameValidator);
                ArgumentNullException.ThrowIfNull(argument: nameSanitizer);
                ArgumentNullException.ThrowIfNull(argument: connectivityState);

                this._approvedNameValidator = approvedNameValidator;
                this._nameSanitizer = nameSanitizer;
                this._connectivityState = connectivityState;
        }

        /// <inheritdoc />
        public string CommandName => COMMAND_NAME;

        /// <inheritdoc />
        public Task<HostCommandResponse> HandleAsync(IReadOnlyDictionary<string, object?> payload, CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: payload);

                string? rawName = CommandPayloadReader.ReadString(payload: payload, key: PAYLOAD_PLAYER_NAME);

                if (string.IsNullOrWhiteSpace(value: rawName))
                {
                        return Task.FromResult(result: this.BuildInvalidResponse(errorMessage: EMPTY_NAME_ERROR));
                }

                // Require an exact (case-insensitive) match against the official approved-names list.
                if (!this._approvedNameValidator.TryMatchApprovedName(rawName: rawName, canonicalName: out string canonicalName))
                {
                        return Task.FromResult(result: this.BuildInvalidResponse(errorMessage: UNAPPROVED_NAME_ERROR));
                }

                // Defense-in-depth: reject names if a configured BlockedWords entry masks the approved name.
                string sanitized = this._nameSanitizer.Sanitize(rawName: canonicalName);

                if (sanitized.Contains(value: MASK_CHARACTER, comparisonType: StringComparison.Ordinal))
                {
                        return Task.FromResult(result: this.BuildInvalidResponse(errorMessage: UNAPPROVED_NAME_ERROR));
                }

                Dictionary<string, object?> stateUpdates = new()
                {
                        [STATE_PLAYER_NAME] = sanitized,
                        [STATE_IS_PLAYER_NAME_VALID] = true,
                        [STATE_PLAYER_NAME_ERROR] = string.Empty
                };

                return Task.FromResult(result: new HostCommandResponse(
                        Succeeded: true,
                        IsOffline: this._connectivityState.IsOffline,
                        StateUpdates: stateUpdates,
                        DataSources: new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>>(),
                        ErrorMessage: null));
        }

        /// <summary>
        /// Builds a response marking <c>isPlayerNameValid</c> false and populating <c>playerNameError</c> for the kiosk UI.
        /// </summary>
        /// <param name="errorMessage">User-facing Danish validation message.</param>
        /// <returns>Host command response containing the validation state updates.</returns>
        private HostCommandResponse BuildInvalidResponse(string errorMessage)
        {
                Dictionary<string, object?> stateUpdates = new()
                {
                        [STATE_IS_PLAYER_NAME_VALID] = false,
                        [STATE_PLAYER_NAME_ERROR] = errorMessage
                };

                return new HostCommandResponse(
                        Succeeded: true,
                        IsOffline: this._connectivityState.IsOffline,
                        StateUpdates: stateUpdates,
                        DataSources: new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>>(),
                        ErrorMessage: null);
        }
}
