namespace ScreenServer.Tests.Highscore;

using ScreenServer.Application.CommandHandlers.Kiosk;
using ScreenServer.Application.Common;
using ScreenServer.Application.Options;
using ScreenServer.Application.Services;
using ScreenServer.Facade.Dtos;
using ScreenServer.Infrastructure.Highscore;
using ScreenServer.Tests.TestDoubles;
using MsOptions = Microsoft.Extensions.Options.Options;

/// <summary>
/// Verifies official Danish approved-name allowlist validation, <see cref="ValidatePlayerNameCommandHandler"/>,
/// and defense-in-depth enforcement in <see cref="SubmitScoreCommandHandler"/>.
/// </summary>
public sealed class ApprovedPlayerNameValidatorTests
{
        private static readonly ApprovedPlayerNameValidator EMBEDDED_VALIDATOR = new();

        /// <summary>
        /// Verifies that official Danish first names (including Æ, Ø, Å, casing variations, and hyphenated names)
        /// match the embedded allowlist and return canonical spelling.
        /// </summary>
        [Theory]
        [InlineData("Andreas", "Andreas")]
        [InlineData("andreas", "Andreas")]
        [InlineData("  FREJA  ", "Freja")]
        [InlineData("søren", "Søren")]
        [InlineData("ægir", "Ægir")]
        [InlineData("øjvind", "Øjvind")]
        [InlineData("åge", "Åge")]
        [InlineData("ane-marie", "Ane-Marie")]
        [InlineData("ajda   filucca", "Ajda Filucca")]
        public void TryMatchApprovedName_ApprovedDanishNames_ReturnsTrueAndCanonicalCasing(string rawName, string expectedCanonical)
        {
                bool isApproved = EMBEDDED_VALIDATOR.TryMatchApprovedName(rawName: rawName, canonicalName: out string canonicalName);

                Assert.True(condition: isApproved);
                Assert.Equal(expected: expectedCanonical, actual: canonicalName);
        }

        /// <summary>
        /// Verifies that blank strings, slurs, gibberish, and unapproved words are rejected.
        /// </summary>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("NotARealName123")]
        [InlineData("fuck")]
        [InlineData("idiot")]
        [InlineData("asdfghjkl")]
        public void TryMatchApprovedName_UnapprovedOrBlankNames_ReturnsFalse(string? rawName)
        {
                bool isApproved = EMBEDDED_VALIDATOR.TryMatchApprovedName(rawName: rawName, canonicalName: out string canonicalName);

                Assert.False(condition: isApproved);
                Assert.Equal(expected: string.Empty, actual: canonicalName);
        }

        /// <summary>
        /// Verifies that <see cref="ValidatePlayerNameCommandHandler"/> marks approved names valid and clears any error message.
        /// </summary>
        [Fact]
        public async Task ValidatePlayerNameHandler_ApprovedName_SetsValidStateAndCanonicalNameAsync()
        {
                ValidatePlayerNameCommandHandler handler = CreateValidateHandler();
                Dictionary<string, object?> payload = new() { ["playerName"] = "  malene " };

                HostCommandResponse response = await handler.HandleAsync(payload: payload, cancellationToken: CancellationToken.None);

                Assert.True(condition: response.Succeeded);
                Assert.Equal(expected: true, actual: response.StateUpdates["isPlayerNameValid"]);
                Assert.Equal(expected: "Malene", actual: response.StateUpdates["playerName"]);
                Assert.Equal(expected: string.Empty, actual: response.StateUpdates["playerNameError"]);
        }

        /// <summary>
        /// Verifies that <see cref="ValidatePlayerNameCommandHandler"/> marks unapproved names invalid and populates a Danish error message.
        /// </summary>
        [Fact]
        public async Task ValidatePlayerNameHandler_UnapprovedName_SetsInvalidStateAndErrorMessageAsync()
        {
                ValidatePlayerNameCommandHandler handler = CreateValidateHandler();
                Dictionary<string, object?> payload = new() { ["playerName"] = "BadSlur999" };

                HostCommandResponse response = await handler.HandleAsync(payload: payload, cancellationToken: CancellationToken.None);

                Assert.True(condition: response.Succeeded);
                Assert.Equal(expected: false, actual: response.StateUpdates["isPlayerNameValid"]);
                string? errorMessage = response.StateUpdates["playerNameError"] as string;
                Assert.False(condition: string.IsNullOrWhiteSpace(value: errorMessage));
        }

        /// <summary>
        /// Verifies that <see cref="ValidatePlayerNameCommandHandler"/> rejects blank names with a Danish prompt.
        /// </summary>
        [Fact]
        public async Task ValidatePlayerNameHandler_BlankName_SetsInvalidStateAndErrorMessageAsync()
        {
                ValidatePlayerNameCommandHandler handler = CreateValidateHandler();
                Dictionary<string, object?> payload = new() { ["playerName"] = "   " };

                HostCommandResponse response = await handler.HandleAsync(payload: payload, cancellationToken: CancellationToken.None);

                Assert.True(condition: response.Succeeded);
                Assert.Equal(expected: false, actual: response.StateUpdates["isPlayerNameValid"]);
                string? errorMessage = response.StateUpdates["playerNameError"] as string;
                Assert.False(condition: string.IsNullOrWhiteSpace(value: errorMessage));
        }

        /// <summary>
        /// Verifies defense-in-depth: <see cref="SubmitScoreCommandHandler"/> drops unapproved names to null even if invoked directly.
        /// </summary>
        [Fact]
        public async Task SubmitScoreHandler_UnapprovedName_DropsNameToNullAsync()
        {
                var options = MsOptions.Create(options: new ScreenServerOptions());
                HubConnectivityState connectivityState = new(options: options, timeProvider: TimeProvider.System);
                CapturingHighscoreServiceClient highscoreClient = new();
                LeaderboardQueryService leaderboardService = new(highscoreClient: highscoreClient);
                StubLocalPackageStore packageStore = new();
                SubmitScoreCommandHandler handler = new(
                        highscoreClient: highscoreClient,
                        leaderboardService: leaderboardService,
                        connectivityState: connectivityState,
                        packageStore: packageStore,
                        nameSanitizer: new PlayerNameSanitizer(options: options),
                        options: options,
                        approvedNameValidator: EMBEDDED_VALIDATOR);

                Dictionary<string, object?> payload = new()
                {
                        ["gameId"] = Guid.NewGuid().ToString(),
                        ["playerName"] = "NotApprovedSlur",
                        ["playerAge"] = 12,
                        ["score"] = 50
                };

                await handler.HandleAsync(payload: payload, cancellationToken: CancellationToken.None);

                Assert.NotNull(@object: highscoreClient.LastRecordedRequest);
                Assert.Null(@object: highscoreClient.LastRecordedRequest.Name);
        }

        private static ValidatePlayerNameCommandHandler CreateValidateHandler()
        {
                var options = MsOptions.Create(options: new ScreenServerOptions());
                HubConnectivityState connectivityState = new(options: options, timeProvider: TimeProvider.System);
                return new ValidatePlayerNameCommandHandler(
                        approvedNameValidator: EMBEDDED_VALIDATOR,
                        nameSanitizer: new PlayerNameSanitizer(options: options),
                        connectivityState: connectivityState);
        }
}
