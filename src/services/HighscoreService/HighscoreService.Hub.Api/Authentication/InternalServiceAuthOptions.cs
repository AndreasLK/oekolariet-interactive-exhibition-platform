namespace HighscoreService.Hub.Api.Authentication
{
        /// <summary>
        /// Configuration options for internal service-to-service access (e.g. EditorService).
        /// </summary>
        public sealed class InternalServiceAuthOptions
        {
                /// <summary>
                /// Configuration section name in appsettings.json.
                /// </summary>
                public const string SECTION_NAME = "InternalServiceAuth";

                /// <summary>
                /// Gets or sets the shared secret accepted in the <c>X-Internal-Api-Key</c> header.
                /// </summary>
                public string? EditorServiceApiKey { get; set; }

                /// <summary>
                /// Gets or sets a value indicating whether unauthenticated requests to EditorService-facing
                /// endpoints are temporarily permitted with a security warning when no auth header is supplied.
                /// </summary>
                public bool AllowUnauthenticatedEditorFallback { get; set; } = true;
        }
}

