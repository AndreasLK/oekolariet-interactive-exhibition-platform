using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace AuthService.Client.Accounts;

// Preserve structured API errors for the presentation layer.
public sealed class AccountApiException : HttpRequestException
{
        public IReadOnlyList<string> ErrorCodes { get; }

        public string? ProblemTitle { get; }


        private AccountApiException(
                HttpStatusCode statusCode,
                string? problemTitle,
                IReadOnlyList<string> errorCodes)
                : base(
                        message: "Account API request failed.",
                        inner: null,
                        statusCode: statusCode)
        {
                this.ProblemTitle = problemTitle;
                this.ErrorCodes = errorCodes;
        }


        internal static async Task<AccountApiException> FromResponseAsync(
                HttpResponseMessage response,
                CancellationToken cancellationToken)
        {
                ProblemResponse? problem = null;

                try
                {
                        problem = await response.Content
                                .ReadFromJsonAsync<ProblemResponse>(
                                        cancellationToken: cancellationToken);
                }
                catch (JsonException)
                {
                        // Fall back to the HTTP status code.
                }
                catch (NotSupportedException)
                {
                        // Not every error response contains JSON.
                }

                return new AccountApiException(
                        statusCode: response.StatusCode,
                        problemTitle: problem?.Title,
                        errorCodes: problem?.ErrorCodes ?? []);
        }


        private sealed record ProblemResponse(
                string? Title,
                string[]? ErrorCodes);
}
