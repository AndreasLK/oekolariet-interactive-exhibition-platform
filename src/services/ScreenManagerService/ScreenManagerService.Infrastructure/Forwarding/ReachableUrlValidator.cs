using System.Net;

namespace ScreenManagerService.Infrastructure.Forwarding;

/// <summary>
/// Validates screen-reported <c>ReachableBaseUrl</c> targets against SSRF and URI scheme rules before direct forwarding.
/// </summary>
/// <remarks>
/// Non-standard SSRF guardrails: Validates screen-reported <c>ReachableBaseUrl</c> targets with an explicit scheme and
/// IP/host blocklist gated by <c>AllowPrivateNetworkForwarding</c> instead of allowing unrestricted forwarding or
/// implementing custom <c>SocketsHttpHandler.ConnectCallback</c> DNS pinning.
/// <para>
/// What we gain (Pros): Simple, zero-socket-hook protection that blocks non-HTTP schemes, always rejects cloud instance
/// metadata (<c>169.254.169.254</c>), and still permits exhibition LAN subnets when <c>AllowPrivateNetworkForwarding</c>
/// is enabled.
/// What we lose (Cons): Checks the parsed URI host prior to <c>HttpClient</c> DNS resolution (so hostnames pointing to
/// internal IPs or DNS-rebinding TOCTOU are not resolved/pinned at connect time), and private-IP forwarding must be
/// explicitly toggled per environment.
/// </para>
/// </remarks>
public static class ReachableUrlValidator
{
        /// <summary>Cloud instance metadata link-local IPv4 address (<c>169.254.169.254</c>), unconditionally blocked.</summary>
        private static readonly IPAddress LINK_LOCAL_METADATA_IP = IPAddress.Parse(ipString: "169.254.169.254");

        /// <summary>
        /// Attempts to validate <paramref name="reachableBaseUrl"/> and combine it with <paramref name="targetPath"/>
        /// into a safe absolute HTTP/HTTPS <see cref="Uri"/>.
        /// </summary>
        /// <remarks>
        /// Ensures any sub-path prefix on <paramref name="reachableBaseUrl"/> is preserved when appending
        /// <paramref name="targetPath"/> and rejects invalid schemes or blocked hosts with a diagnostic reason.
        /// </remarks>
        /// <param name="reachableBaseUrl">The base URL reported by the screen during enrollment or heartbeat.</param>
        /// <param name="targetPath">The relative command path to append to the base URL.</param>
        /// <param name="allowPrivateNetworks">
        /// <see langword="true"/> to permit <c>localhost</c>, loopback, and RFC 1918 private IPv4 ranges for LAN screens;
        /// <see langword="false"/> to reject them. Cloud metadata (<c>169.254.169.254</c>) is always rejected.
        /// </param>
        /// <param name="targetUri">When this method returns <see langword="true"/>, the validated combined target <see cref="Uri"/>; otherwise <see langword="null"/>.</param>
        /// <param name="rejectionReason">When this method returns <see langword="false"/>, a human-readable policy or parse failure reason; otherwise <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the combined URI passed validation; otherwise <see langword="false"/>.</returns>
        public static bool TryBuildSafeTargetUri(
                string reachableBaseUrl,
                string targetPath,
                bool allowPrivateNetworks,
                out Uri? targetUri,
                out string? rejectionReason)
        {
                targetUri = null;
                rejectionReason = null;

                // Restrict forwarding to HTTP/HTTPS so file://, ftp://, or custom URI schemes can never be invoked.
                if (!Uri.TryCreate(uriString: reachableBaseUrl, uriKind: UriKind.Absolute, result: out Uri? baseUri)
                        || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
                {
                        rejectionReason = "ReachableBaseUrl must be an absolute HTTP or HTTPS URI.";
                        return false;
                }

                // Enforce SSRF host/IP policy before normalizing or combining the target path.
                if (IsBlockedHost(uri: baseUri, allowPrivateNetworks: allowPrivateNetworks))
                {
                        rejectionReason = $"ReachableBaseUrl host '{baseUri.Host}' is blocked by forwarding policy.";
                        return false;
                }

                // Ensure trailing '/' on base and no leading '/' on path so Uri.TryCreate appends under any base sub-path
                // rather than resetting to the host root (RFC 3986 relative resolution rule).
                string normalizedBase = reachableBaseUrl.EndsWith(value: "/", comparisonType: StringComparison.Ordinal)
                        ? reachableBaseUrl
                        : reachableBaseUrl + "/";
                string normalizedPath = targetPath.TrimStart(trimChar: '/');

                if (!Uri.TryCreate(baseUri: new Uri(uriString: normalizedBase), relativeUri: normalizedPath, result: out Uri? combined))
                {
                        rejectionReason = "Combined forward target URI is invalid.";
                        return false;
                }

                targetUri = combined;
                return true;
        }

        /// <summary>
        /// Determines whether the host component of <paramref name="uri"/> violates the SSRF forwarding policy.
        /// </summary>
        /// <param name="uri">The parsed absolute base <see cref="Uri"/>.</param>
        /// <param name="allowPrivateNetworks">Whether <c>localhost</c>, loopback, and RFC 1918 private IPv4 addresses are allowed.</param>
        /// <returns><see langword="true"/> if forwarding to this host is prohibited; otherwise <see langword="false"/>.</returns>
        private static bool IsBlockedHost(Uri uri, bool allowPrivateNetworks)
        {
                // When the host is a DNS name rather than a literal IP, block "localhost" unless private forwarding is enabled.
                if (!IPAddress.TryParse(ipString: uri.Host, address: out IPAddress? ip))
                {
                        return !allowPrivateNetworks && uri.Host.Equals(value: "localhost", comparisonType: StringComparison.OrdinalIgnoreCase);
                }

                // Unconditionally block cloud IMDS link-local IP (169.254.169.254), even in LAN/private-network deployments.
                if (ip.Equals(comparand: LINK_LOCAL_METADATA_IP))
                {
                        return true;
                }

                // Allow loopback and RFC 1918 addresses when exhibition screens reside on private LAN/VPN subnets.
                if (allowPrivateNetworks)
                {
                        return false;
                }

                // IPAddress.IsLoopback covers both 127.0.0.0/8 and IPv6 ::1; IsPrivateIpv4 handles RFC 1918 IPv4 literals
                // (IPv6 ULA/link-local and IPv4-mapped IPv6 literals are outside this check).
                return IPAddress.IsLoopback(address: ip) || IsPrivateIpv4(ip: ip);
        }

        /// <summary>
        /// Checks whether <paramref name="ip"/> falls within RFC 1918 private IPv4 address blocks.
        /// </summary>
        /// <param name="ip">The parsed literal <see cref="IPAddress"/>.</param>
        /// <returns><see langword="true"/> for <c>10.0.0.0/8</c>, <c>172.16.0.0/12</c>, or <c>192.168.0.0/16</c>; otherwise <see langword="false"/>.</returns>
        private static bool IsPrivateIpv4(IPAddress ip)
        {
                byte[] bytes = ip.GetAddressBytes();

                // Guard against IPv6 (16-byte) addresses; RFC 1918 ranges apply strictly to 4-byte IPv4 addresses.
                if (bytes.Length != 4)
                {
                        return false;
                }

                // Match 10.0.0.0/8, 172.16.0.0/12 (172.16..172.31), and 192.168.0.0/16.
                return bytes[0] == 10
                        || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                        || (bytes[0] == 192 && bytes[1] == 168);
        }
}
