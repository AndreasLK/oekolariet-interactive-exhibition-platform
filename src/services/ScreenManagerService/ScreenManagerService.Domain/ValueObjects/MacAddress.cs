using System.Text.RegularExpressions;
using ScreenManagerService.Domain.Common;
using ScreenManagerService.Domain.Exceptions;

namespace ScreenManagerService.Domain.ValueObjects;

/// <summary>
/// Represents a validated, canonically formatted IEEE 802 MAC address (<c>AA:BB:CC:DD:EE:FF</c>).
/// </summary>
/// <remarks>
/// Non-standard MAC address normalization: Eagerly accepts colon-delimited, hyphen-delimited, or bare 12-character hex inputs and normalizes them into an uppercase <c>AA:BB:CC:DD:EE:FF</c> string (<see cref="DomainConstants.MAC_ADDRESS_LENGTH"/> = 17) rather than storing raw caller strings or a 6-byte binary column.
/// <para>What we gain (Pros): Deterministic string equality, human-readable database diagnostics, and reliable SQL filtered unique index lookups regardless of OS formatting conventions (Windows hyphens vs. Linux colons). What we lose (Cons): Consumes 17 characters instead of 6 raw bytes in storage and requires callers to parse inputs through <see cref="Parse"/> or <see cref="TryParse"/>.</para>
/// </remarks>
public sealed partial record MacAddress
{
        /// <summary>
        /// Compiled regular expression matching exactly 12 hexadecimal characters with no delimiters.
        /// </summary>
        private static readonly Regex HEX_ONLY_PATTERN = CreateHexPattern();

        /// <summary>
        /// Initializes a new <see cref="MacAddress"/> with an already-normalized canonical value.
        /// </summary>
        /// <param name="value">The validated uppercase colon-delimited MAC address string.</param>
        private MacAddress(string value)
        {
                // Constructor stays private so every instance is guaranteed to have passed TryParse normalization and hex validation.
                this.Value = value;
        }

        /// <summary>Gets the canonical uppercase colon-delimited MAC address string (<c>AA:BB:CC:DD:EE:FF</c>).</summary>
        public string Value { get; }

        /// <summary>
        /// Parses and normalizes a MAC address string, throwing <see cref="DomainValidationException"/> if invalid.
        /// </summary>
        /// <param name="rawMac">The raw MAC address in colon (<c>AA:BB:...</c>), hyphen (<c>AA-BB-...</c>), or plain 12-hex format.</param>
        /// <returns>A normalized <see cref="MacAddress"/> instance.</returns>
        /// <exception cref="DomainValidationException">Thrown when <paramref name="rawMac"/> is null, whitespace, or does not contain exactly 12 hexadecimal characters.</exception>
        public static MacAddress Parse(string? rawMac)
        {
                // Delegate all normalization and pattern checks to TryParse so strict and non-throwing paths share one invariant.
                if (TryParse(rawMac: rawMac, parsed: out MacAddress? result) && result is not null)
                {
                        return result;
                }

                throw new DomainValidationException(message: $"Invalid MAC address '{rawMac}'. Expected 12 hexadecimal characters.");
        }

        /// <summary>
        /// Attempts to parse and normalize a MAC address string into canonical <c>AA:BB:CC:DD:EE:FF</c> form.
        /// </summary>
        /// <param name="rawMac">The raw MAC address input in colon, hyphen, or plain hex notation.</param>
        /// <param name="parsed">When this method returns <see langword="true"/>, contains the normalized <see cref="MacAddress"/>; otherwise <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if <paramref name="rawMac"/> is a valid 48-bit MAC address; otherwise <see langword="false"/>.</returns>
        public static bool TryParse(string? rawMac, out MacAddress? parsed)
        {
                parsed = null;
                // Reject null or blank inputs early before allocating trimmed or replaced strings.
                if (string.IsNullOrWhiteSpace(value: rawMac))
                {
                        return false;
                }

                // Strip common separators so colon, hyphen, and plain 12-hex formats normalize identically.
                string stripped = rawMac.Trim()
                        .Replace(oldValue: ":", newValue: string.Empty, comparisonType: StringComparison.Ordinal)
                        .Replace(oldValue: "-", newValue: string.Empty, comparisonType: StringComparison.Ordinal);

                // Ensure only 12 hexadecimal characters remain; dot-separated Cisco formats or non-hex bytes are rejected.
                if (!HEX_ONLY_PATTERN.IsMatch(input: stripped))
                {
                        return false;
                }

                // Canonicalize to uppercase invariant and insert colons between every two-character octet.
                string upper = stripped.ToUpperInvariant();
                string formatted = string.Join(
                        separator: ":",
                        values: Enumerable.Range(start: 0, count: 6).Select(selector: i => upper.Substring(startIndex: i * 2, length: 2)));

                parsed = new MacAddress(value: formatted);
                return true;
        }

        /// <summary>
        /// Returns the canonical colon-delimited MAC address string.
        /// </summary>
        /// <returns>The normalized <see cref="Value"/> string.</returns>
        public override string ToString()
        {
                // Return the pre-formatted canonical Value directly rather than recomputing formatting.
                return this.Value;
        }

        /// <summary>
        /// Source-generated regex factory matching an exact 12-character hexadecimal string.
        /// </summary>
        /// <returns>A compiled <see cref="Regex"/> instance for 12-hex validation.</returns>
        [GeneratedRegex(pattern: "^[0-9A-Fa-f]{12}$")]
        private static partial Regex CreateHexPattern();
}

