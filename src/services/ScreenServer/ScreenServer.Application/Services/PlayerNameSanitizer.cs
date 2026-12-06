namespace ScreenServer.Application.Services;

using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using ScreenServer.Application.Options;
using ScreenServer.Domain.Common;

/// <summary>
/// Sanitizes guest-entered display names on the Screen Server host boundary before submitting to Highscore Service.
/// </summary>
/// <remarks>
/// Trade-off: Masks configured profanity with <c>*</c> and falls back to <c>Guest</c> for blank completed plays,
/// while <see cref="ScreenServer.Application.CommandHandlers.Kiosk.SubmitScoreCommandHandler"/> skips sanitization
/// for blank timed-out plays so abandonment statistics can distinguish anonymous timeouts from active guests.
/// </remarks>
public sealed class PlayerNameSanitizer
{
        private const char MASK_CHARACTER = '*';
        private readonly IOptions<ScreenServerOptions> _options;

        /// <summary>
        /// Initializes a new instance of <see cref="PlayerNameSanitizer"/>.
        /// </summary>
        /// <param name="options">Configuration options supplying the blocked-word list.</param>
        public PlayerNameSanitizer(IOptions<ScreenServerOptions> options)
        {
                ArgumentNullException.ThrowIfNull(argument: options);
                this._options = options;
        }

        /// <summary>
        /// Trims, strips non-whitespace control characters, masks configured profanity, and clamps length.
        /// </summary>
        /// <param name="rawName">Unvalidated player name from the kiosk UI.</param>
        /// <returns>A safe, non-empty display name.</returns>
        public string Sanitize(string? rawName)
        {
                if (string.IsNullOrWhiteSpace(value: rawName))
                {
                        return ScreenServerConstants.DEFAULT_PLAYER_NAME;
                }

                // Preserve whitespace control chars (like tabs) until Regex.Replace collapses them to spaces.
                string cleaned = new(value: rawName.Where(predicate: static ch => !char.IsControl(c: ch) || char.IsWhiteSpace(c: ch)).ToArray());
                cleaned = Regex.Replace(input: cleaned.Trim(), pattern: @"\s+", replacement: " ");

                if (string.IsNullOrWhiteSpace(value: cleaned))
                {
                        return ScreenServerConstants.DEFAULT_PLAYER_NAME;
                }

                // Mask profanity after collapsing whitespace so embedded tabs/newlines cannot split a blocked word.
                cleaned = this.MaskBlockedWords(input: cleaned);

                if (cleaned.Length > ScreenServerConstants.MAX_PLAYER_NAME_LENGTH)
                {
                        // Trim trailing space after slicing so names never end on a dangling space.
                        cleaned = cleaned[..ScreenServerConstants.MAX_PLAYER_NAME_LENGTH].TrimEnd();
                }

                return string.IsNullOrWhiteSpace(value: cleaned)
                        ? ScreenServerConstants.DEFAULT_PLAYER_NAME
                        : cleaned;
        }

        /// <summary>
        /// Replaces configured blocked words with equal-length <c>*</c> masks using whole-word boundaries.
        /// </summary>
        /// <param name="input">Whitespace-normalized player name.</param>
        /// <returns>Masked display name.</returns>
        private string MaskBlockedWords(string input)
        {
                string[] blockedWords = this._options.Value.BlockedWords;

                if (blockedWords.Length == 0)
                {
                        return input;
                }

                string result = input;

                foreach (string word in blockedWords)
                {
                        if (string.IsNullOrWhiteSpace(value: word))
                        {
                                continue;
                        }

                        // Match whole words (\b...\b) case-insensitively so benign substrings (like "classic") are not falsely masked.
                        string escaped = Regex.Escape(str: word.Trim());
                        string mask = new(c: MASK_CHARACTER, count: word.Trim().Length);
                        result = Regex.Replace(
                                input: result,
                                pattern: $@"\b{escaped}\b",
                                replacement: mask,
                                options: RegexOptions.IgnoreCase);
                }

                return result;
        }
}

