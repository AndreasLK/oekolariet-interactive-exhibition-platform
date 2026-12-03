using System.Net;
using ScreenManagerService.Domain.Common;

namespace ScreenManagerService.Api.Common;

/// <summary>
/// Extracts, normalizes, and bounds the remote client IP address from <see cref="HttpContext.Connection"/> for
/// rate-limit partitioning and screen heartbeat telemetry.
/// </summary>
public static class ClientIpResolver
{
        /// <summary>
        /// Resolves the remote client IP address populated by <c>ForwardedHeadersMiddleware</c> or the direct TCP socket,
        /// unwrapping IPv4-mapped IPv6 addresses and truncating to <see cref="DomainConstants.MAX_IP_ADDRESS_LENGTH"/>.
        /// </summary>
        /// <param name="httpContext">The current HTTP request context.</param>
        /// <returns>
        /// A normalized IPv4/IPv6 string suitable for persistence and rate-limit partition keys, or <see langword="null"/>
        /// when <see cref="ConnectionInfo.RemoteIpAddress"/> is unavailable (such as in-memory test servers).
        /// </returns>
        public static string? ResolveRemoteIp(HttpContext httpContext)
        {
                // In-memory TestServer or Unix domain sockets may leave RemoteIpAddress null.
                IPAddress? remoteIp = httpContext.Connection.RemoteIpAddress;
                if (remoteIp is null)
                {
                        return null;
                }

                // Dual-stack sockets report IPv4 clients as ::ffff:x.x.x.x; unwrap to canonical IPv4 for consistent logs and partitions.
                IPAddress normalized = remoteIp.IsIPv4MappedToIPv6
                        ? remoteIp.MapToIPv4()
                        : remoteIp;

                // Enforce the domain column length ceiling (e.g., if a scoped IPv6 address includes a long interface suffix).
                string text = normalized.ToString();
                return text.Length <= DomainConstants.MAX_IP_ADDRESS_LENGTH
                        ? text
                        : text[..DomainConstants.MAX_IP_ADDRESS_LENGTH];
        }
}

