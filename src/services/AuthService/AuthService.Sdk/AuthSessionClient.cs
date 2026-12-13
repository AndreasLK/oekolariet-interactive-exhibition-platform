using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace AuthService.Sdk;

// Shared browser authentication client.
// Access tokens stay in memory; refresh tokens stay in HttpOnly cookies.
public sealed class AuthSessionClient : IDisposable
{
        private const int REFRESH_BUFFER_SECONDS = 60;

        private readonly HttpClient _httpClient;

        // Serialize session operations to prevent concurrent token rotation.
        private readonly SemaphoreSlim _sessionLock = new(1, 1);

        private AccessTokenResponse? _session;
        private bool _restoreAttempted;

        public bool IsAuthenticated => this._session is not null;

        public event Action? Changed;


        public AuthSessionClient(Uri origin)
        {
                this._httpClient = new HttpClient
                {
                        BaseAddress = origin
                };
        }


        public async Task<bool> LoginAsync(
                string username,
                string password,
                CancellationToken cancellationToken = default)
        {
                await this._sessionLock.WaitAsync(cancellationToken);

                try
                {
                        this._restoreAttempted = true;

                        using HttpRequestMessage request =
                                CreateRequest(path: "api/auth/login");

                        request.Content = JsonContent.Create(
                                new { username, password });

                        this.SetSession(session: null);

                        return await this.AuthenticateAsync(
                                request: request,
                                cancellationToken: cancellationToken);
                }
                finally
                {
                        this._sessionLock.Release();
                }
        }


        public async Task<bool> RestoreAsync(
                CancellationToken cancellationToken = default)
        {
                await this._sessionLock.WaitAsync(cancellationToken);

                try
                {
                        if (this._restoreAttempted)
                        {
                                return this.IsAuthenticated;
                        }

                        this._restoreAttempted = true;

                        // Restore the session using the browser's HttpOnly cookie.
                        return await this.RefreshCoreAsync(cancellationToken);
                }
                finally
                {
                        this._sessionLock.Release();
                }
        }


        public async Task<string?> GetAccessTokenAsync(
                CancellationToken cancellationToken = default)
        {
                await this._sessionLock.WaitAsync(cancellationToken);

                try
                {
                        if (this._session is null)
                        {
                                return null;
                        }

                        // Refresh shortly before expiry, only when needed.
                        if (this._session.ExpiresAtUtc
                                <= DateTimeOffset.UtcNow.AddSeconds(REFRESH_BUFFER_SECONDS))
                        {
                                await this.RefreshCoreAsync(cancellationToken);
                        }

                        return this._session?.AccessToken;
                }
                finally
                {
                        this._sessionLock.Release();
                }
        }


        public async Task InvalidateAsync(string accessToken)
        {
                await this._sessionLock.WaitAsync();

                try
                {
                        // An older request must not invalidate a newer token.
                        if (this._session?.AccessToken == accessToken)
                        {
                                this.SetSession(session: null);
                        }
                }
                finally
                {
                        this._sessionLock.Release();
                }
        }


        /// <summary>
        /// Attempts to recover the session via the refresh cookie when an API returns 401 Unauthorized.
        /// </summary>
        public async Task<bool> TryRefreshAfterUnauthorizedAsync(
                string rejectedAccessToken,
                CancellationToken cancellationToken = default)
        {
                await this._sessionLock.WaitAsync(cancellationToken);

                try
                {
                        if (this._session is null)
                        {
                                return false;
                        }

                        // Another concurrent request already rotated to a newer access token.
                        if (!string.Equals(
                                a: this._session.AccessToken,
                                b: rejectedAccessToken,
                                comparisonType: StringComparison.Ordinal))
                        {
                                return true;
                        }

                        try
                        {
                                return await this.RefreshCoreAsync(cancellationToken);
                        }
                        catch (Exception) when (!cancellationToken.IsCancellationRequested)
                        {
                                return false;
                        }
                }
                finally
                {
                        this._sessionLock.Release();
                }
        }


        public async Task LogoutAsync(
                CancellationToken cancellationToken = default)
        {
                await this._sessionLock.WaitAsync(cancellationToken);

                try
                {
                        this._restoreAttempted = true;

                        using HttpRequestMessage request =
                                CreateRequest(path: "api/auth/logout");

                        using HttpResponseMessage response =
                                await this._httpClient.SendAsync(
                                        request: request,
                                        cancellationToken: cancellationToken);

                        response.EnsureSuccessStatusCode();
                }
                finally
                {
                        // Always remove the local access token.
                        this.SetSession(session: null);
                        this._sessionLock.Release();
                }
        }


        private async Task<bool> RefreshCoreAsync(
                CancellationToken cancellationToken)
        {
                using HttpRequestMessage request =
                        CreateRequest(path: "api/auth/refresh");

                try
                {
                        return await this.AuthenticateAsync(
                                request: request,
                                cancellationToken: cancellationToken);
                }
                catch
                {
                        // Never automatically replay an ambiguous refresh.
                        this.SetSession(session: null);
                        throw;
                }
        }


        private async Task<bool> AuthenticateAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
        {
                using HttpResponseMessage response =
                        await this._httpClient.SendAsync(
                                request: request,
                                cancellationToken: cancellationToken);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                        this.SetSession(session: null);
                        return false;
                }

                response.EnsureSuccessStatusCode();

                AccessTokenResponse? session =
                        await response.Content.ReadFromJsonAsync<AccessTokenResponse>(
                                cancellationToken: cancellationToken);

                if (session is null
                        || string.IsNullOrWhiteSpace(session.AccessToken)
                        || session.ExpiresAtUtc <= DateTimeOffset.UtcNow)
                {
                        throw new InvalidOperationException(
                                message: "Invalid authentication response.");
                }

                this.SetSession(session: session);

                return true;
        }


        private static HttpRequestMessage CreateRequest(string path)
        {
                HttpRequestMessage request = new(
                        method: HttpMethod.Post,
                        requestUri: path);

                // The browser manages the refresh cookie.
                request.SetBrowserRequestCredentials(
                        BrowserRequestCredentials.SameOrigin);

                request.SetBrowserRequestOption(
                        "redirect",
                        "error");

                request.Headers.Add(
                        name: "X-Oekolariet-CSRF",
                        value: "1");

                return request;
        }


        private void SetSession(AccessTokenResponse? session)
        {
                this._session = session;
                this.Changed?.Invoke();
        }


        public void Dispose()
        {
                this._httpClient.Dispose();
                this._sessionLock.Dispose();
        }


        private sealed record AccessTokenResponse(
                string AccessToken,
                DateTimeOffset ExpiresAtUtc);
}
