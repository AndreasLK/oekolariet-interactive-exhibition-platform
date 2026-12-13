namespace ScreenServer.Application.Services;

using System.Collections.Frozen;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using ScreenServer.Application.Interfaces.Services;

/// <summary>
/// Validates player names against the embedded list of approved Danish first names so slurs and
/// arbitrary strings cannot be submitted to the exhibition leaderboard.
/// </summary>
public sealed class ApprovedPlayerNameValidator : IApprovedPlayerNameValidator
{
        private const string EMBEDDED_RESOURCE_NAME = "ScreenServer.Application.Resources.approved-names.txt";

        private readonly FrozenDictionary<string, string> _approvedNames;

        /// <summary>
        /// Initializes a new instance of <see cref="ApprovedPlayerNameValidator"/> using the embedded
        /// official Danish approved-names list.
        /// </summary>
        public ApprovedPlayerNameValidator()
                : this(approvedNames: LoadEmbeddedApprovedNames())
        {
        }

        /// <summary>
        /// Initializes a new instance of <see cref="ApprovedPlayerNameValidator"/> with an explicit set of approved names.
        /// Kept private so dependency injection always selects the parameterless constructor loading the embedded list.
        /// </summary>
        /// <param name="approvedNames">Approved first names to allow.</param>
        private ApprovedPlayerNameValidator(IEnumerable<string> approvedNames)
        {
                ArgumentNullException.ThrowIfNull(argument: approvedNames);

                Dictionary<string, string> lookup = new(comparer: StringComparer.OrdinalIgnoreCase);

                foreach (string entry in approvedNames)
                {
                        string normalized = NormalizeWhitespace(rawName: entry);

                        if (string.IsNullOrWhiteSpace(value: normalized))
                        {
                                continue;
                        }

                        // Keep the first canonical casing encountered for each case-insensitive key.
                        lookup.TryAdd(key: normalized, value: normalized);
                }

                this._approvedNames = lookup.ToFrozenDictionary(comparer: StringComparer.OrdinalIgnoreCase);
        }

        /// <inheritdoc />
        public bool TryMatchApprovedName(string? rawName, out string canonicalName)
        {
                string normalized = NormalizeWhitespace(rawName: rawName);

                if (string.IsNullOrWhiteSpace(value: normalized))
                {
                        canonicalName = string.Empty;
                        return false;
                }

                if (this._approvedNames.TryGetValue(key: normalized, value: out string? matchedName))
                {
                        canonicalName = matchedName;
                        return true;
                }

                canonicalName = string.Empty;
                return false;
        }

        /// <inheritdoc />
        public bool IsApproved(string? rawName)
        {
                return this.TryMatchApprovedName(rawName: rawName, canonicalName: out _);
        }

        /// <summary>
        /// Strips non-whitespace control characters, trims, and collapses internal whitespace into single spaces.
        /// </summary>
        /// <param name="rawName">Raw input string.</param>
        /// <returns>Normalized string, or <see cref="string.Empty"/> when blank.</returns>
        private static string NormalizeWhitespace(string? rawName)
        {
                if (string.IsNullOrWhiteSpace(value: rawName))
                {
                        return string.Empty;
                }

                // Strip non-whitespace control characters first so embedded control codes cannot bypass matching.
                string withoutControls = new(value: rawName.Where(predicate: static ch => !char.IsControl(c: ch) || char.IsWhiteSpace(c: ch)).ToArray());

                return Regex.Replace(input: withoutControls.Trim(), pattern: @"\s+", replacement: " ");
        }

        /// <summary>
        /// Reads all approved names from the embedded UTF-8 newline-delimited resource file.
        /// </summary>
        /// <returns>Sequence of approved first names.</returns>
        private static List<string> LoadEmbeddedApprovedNames()
        {
                Assembly assembly = typeof(ApprovedPlayerNameValidator).Assembly;
                using Stream? stream = assembly.GetManifestResourceStream(name: EMBEDDED_RESOURCE_NAME);

                if (stream is null)
                {
                        throw new InvalidOperationException(message: $"Embedded approved-names resource '{EMBEDDED_RESOURCE_NAME}' was not found.");
                }

                List<string> names = [];
                using StreamReader reader = new(stream: stream, encoding: Encoding.UTF8);

                while (reader.ReadLine() is string line)
                {
                        if (!string.IsNullOrWhiteSpace(value: line))
                        {
                                names.Add(item: line);
                        }
                }

                return names;
        }
}
