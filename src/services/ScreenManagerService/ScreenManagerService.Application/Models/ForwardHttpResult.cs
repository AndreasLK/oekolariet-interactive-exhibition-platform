namespace ScreenManagerService.Application.Models;

/// <summary>
/// Represents the outcome of a direct HTTP forwarding attempt to a screen's reachable base URL.
/// </summary>
/// <remarks>
/// Non-standard transport result pattern: Returns an explicit outcome record from <see cref="Interfaces.IScreenRequestForwarder.ForwardAsync"/>
/// instead of throwing <see cref="HttpRequestException"/> or <see cref="TaskCanceledException"/> on network failures, timeouts, or non-2xx responses.
/// <para>
/// What we gain (Pros): Clean control flow in <see cref="CommandHandlers.DispatchScreenRequestCommandHandler"/> for seamless queue fallback without exception-handling overhead on expected offline kiosks.
/// What we lose (Cons): Callers must always check <paramref name="Succeeded"/> before assuming a valid HTTP response was received.
/// </para>
/// </remarks>
/// <param name="Succeeded"><see langword="true"/> when the screen returned a 2xx HTTP status code; otherwise <see langword="false"/>.</param>
/// <param name="StatusCode">The upstream HTTP status code when a response was received, or <see langword="null"/> on transport/timeout/SSRF failure.</param>
/// <param name="ResponseBody">The optional response payload returned by the screen.</param>
/// <param name="FailureReason">A diagnostic error description when <paramref name="Succeeded"/> is <see langword="false"/>.</param>
public sealed record ForwardHttpResult(
        bool Succeeded,
        int? StatusCode,
        string? ResponseBody,
        string? FailureReason);

