using System.Net.Http.Json;

namespace AuthService.Sdk.Accounts;

// Encapsulates REST communication for account administration.
// Authentication is delegated to the shared bearer token handler.
public sealed class AccountApiClient : IDisposable
{
        private const string ACCOUNTS_PATH = "api/accounts";

        private readonly HttpClient _httpClient;


        public AccountApiClient(
                AuthSessionClient session,
                Uri origin)
        {
                // Restrict access tokens to the account API.
                this._httpClient = new HttpClient(
                        handler: new BearerTokenHandler(
                                session: session,
                                origin: origin,
                                allowedPath: "/api/accounts")
                        {
                                InnerHandler = new HttpClientHandler()
                        })
                {
                        BaseAddress = origin
                };
        }


        public async Task<IReadOnlyList<AccountResponse>> ListAsync(
                CancellationToken cancellationToken = default)
        {
                using HttpResponseMessage response =
                        await this.SendAsync(
                                method: HttpMethod.Get,
                                path: ACCOUNTS_PATH,
                                cancellationToken: cancellationToken);

                return await response.Content
                        .ReadFromJsonAsync<AccountResponse[]>(
                                cancellationToken: cancellationToken)
                        ?? [];
        }


        public async Task<AccountResponse> GetAsync(
                Guid id,
                CancellationToken cancellationToken = default)
        {
                using HttpResponseMessage response =
                        await this.SendAsync(
                                method: HttpMethod.Get,
                                path: $"{ACCOUNTS_PATH}/{id}",
                                cancellationToken: cancellationToken);

                return await response.Content
                        .ReadFromJsonAsync<AccountResponse>(
                                cancellationToken: cancellationToken)
                        ?? throw new InvalidOperationException(
                                message: "Account response is missing.");
        }


        public Task CreateAsync(
                string username,
                string password,
                string role,
                CancellationToken cancellationToken = default)
        {
                return this.WriteAsync(
                        method: HttpMethod.Post,
                        path: ACCOUNTS_PATH,
                        content: JsonContent.Create(
                                new { username, password, role }),
                        cancellationToken: cancellationToken);
        }


        public Task UpdateAsync(
                Guid id,
                string username,
                string role,
                bool isActive,
                CancellationToken cancellationToken = default)
        {
                return this.WriteAsync(
                        method: HttpMethod.Put,
                        path: $"{ACCOUNTS_PATH}/{id}",
                        content: JsonContent.Create(
                                new { username, role, isActive }),
                        cancellationToken: cancellationToken);
        }


        public Task DeleteAsync(
                Guid id,
                CancellationToken cancellationToken = default)
        {
                return this.WriteAsync(
                        method: HttpMethod.Delete,
                        path: $"{ACCOUNTS_PATH}/{id}",
                        content: null,
                        cancellationToken: cancellationToken);
        }


        public Task ChangePermissionAsync(
                Guid id,
                string permission,
                bool? isAllowed,
                CancellationToken cancellationToken = default)
        {
                string permissionPath =
                        Uri.EscapeDataString(permission);

                // Null restores the default permission of the role.
                return this.WriteAsync(
                        method: HttpMethod.Put,
                        path: $"{ACCOUNTS_PATH}/{id}/permissions/{permissionPath}",
                        content: JsonContent.Create(new { isAllowed }),
                        cancellationToken: cancellationToken);
        }


        public Task ResetPasswordAsync(
                Guid id,
                string newPassword,
                CancellationToken cancellationToken = default)
        {
                return this.WriteAsync(
                        method: HttpMethod.Put,
                        path: $"{ACCOUNTS_PATH}/{id}/password",
                        content: JsonContent.Create(new { newPassword }),
                        cancellationToken: cancellationToken);
        }


        private async Task WriteAsync(
                HttpMethod method,
                string path,
                HttpContent? content,
                CancellationToken cancellationToken)
        {
                using HttpResponseMessage response =
                        await this.SendAsync(
                                method: method,
                                path: path,
                                cancellationToken: cancellationToken,
                                content: content);
        }


        private async Task<HttpResponseMessage> SendAsync(
                HttpMethod method,
                string path,
                CancellationToken cancellationToken,
                HttpContent? content = null)
        {
                using HttpRequestMessage request = new(
                        method: method,
                        requestUri: path);

                request.Content = content;

                // The shared handler manages tokens and trusted destinations.
                HttpResponseMessage response =
                        await this._httpClient.SendAsync(
                                request: request,
                                cancellationToken: cancellationToken);

                try
                {
                        // Preserve structured validation errors for the UI.
                        if (!response.IsSuccessStatusCode)
                        {
                                throw await AccountApiException.FromResponseAsync(
                                        response: response,
                                        cancellationToken: cancellationToken);
                        }

                        return response;
                }
                catch
                {
                        response.Dispose();
                        throw;
                }
        }


        public void Dispose()
        {
                this._httpClient.Dispose();
        }
}
