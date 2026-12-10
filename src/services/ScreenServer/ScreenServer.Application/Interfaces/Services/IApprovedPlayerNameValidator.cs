namespace ScreenServer.Application.Interfaces.Services;

/// <summary>
/// Validates guest-entered player names against the official Danish list of approved first names.
/// </summary>
public interface IApprovedPlayerNameValidator
{
        /// <summary>
        /// Checks whether <paramref name="rawName"/> matches an approved first name (case-insensitively)
        /// and returns the canonical spelling when matched.
        /// </summary>
        /// <param name="rawName">Unvalidated player name entered on the kiosk.</param>
        /// <param name="canonicalName">The canonical approved name when valid; otherwise <see cref="string.Empty"/>.</param>
        /// <returns><c>true</c> when the name is on the approved list; otherwise <c>false</c>.</returns>
        public bool TryMatchApprovedName(string? rawName, out string canonicalName);

        /// <summary>
        /// Determines whether <paramref name="rawName"/> matches an approved first name.
        /// </summary>
        /// <param name="rawName">Unvalidated player name entered on the kiosk.</param>
        /// <returns><c>true</c> when the name is on the approved list; otherwise <c>false</c>.</returns>
        public bool IsApproved(string? rawName);
}
