using System.Text.Json;
using HighscoreService.Application.Options;
using Microsoft.Extensions.Options;

namespace HighscoreService.Screen.Infrastructure.Sync
{
        /// <summary>
        /// Loads the exhibition screen's shared <c>ScreenManagerService</c> credential (<c>ScreenId</c> + bearer secret)
        /// provisioned by <c>ScreenServer</c>.
        /// </summary>
        /// <remarks>
        /// Reading the shared <c>screen-manager-identity.json</c> file ensures each physical kiosk has one enrollment,
        /// one approval, and one revocable secret across both <c>ScreenManagerService</c> and <c>HighscoreService</c>.
        /// </remarks>
        public sealed class ScreenIdentityStore(IOptions<ScreenSyncOptions> options)
        {
                private const string DEFAULT_IDENTITY_FILE_NAME = "screen-manager-identity.json";

                private static readonly JsonSerializerOptions JSON_OPTIONS = new(JsonSerializerDefaults.Web);

                private readonly string _filePath = ResolveFilePath(options.Value.IdentityFilePath);
                private readonly SemaphoreSlim _gate = new(1, 1);
                private ScreenIdentity? _cached;
                private DateTime _cachedLastWriteUtc;

                /// <summary>
                /// Loads the current screen identity from disk if provisioned by <c>ScreenServer</c>,
                /// refreshing automatically whenever the underlying file is created or rotated.
                /// </summary>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>The screen identity credential if available and valid; otherwise <see langword="null"/>.</returns>
                public async Task<ScreenIdentity?> TryLoadAsync(CancellationToken cancellationToken)
                {
                        // Avoid blocking on the semaphore when the file has not yet been written by ScreenServer.
                        if (!File.Exists(this._filePath))
                        {
                                return null;
                        }

                        DateTime currentWriteUtc = File.GetLastWriteTimeUtc(this._filePath);
                        if (this._cached is not null && currentWriteUtc == this._cachedLastWriteUtc)
                        {
                                return this._cached;
                        }

                        await this._gate.WaitAsync(cancellationToken);
                        try
                        {
                                if (!File.Exists(this._filePath))
                                {
                                        this._cached = null;
                                        return null;
                                }

                                currentWriteUtc = File.GetLastWriteTimeUtc(this._filePath);
                                if (this._cached is not null && currentWriteUtc == this._cachedLastWriteUtc)
                                {
                                        return this._cached;
                                }

                                string existingJson = await File.ReadAllTextAsync(this._filePath, cancellationToken);
                                ScreenIdentity? loaded = JsonSerializer.Deserialize<ScreenIdentity>(existingJson, JSON_OPTIONS);
                                if (loaded is null || loaded.ScreenId == Guid.Empty || string.IsNullOrWhiteSpace(loaded.Secret))
                                {
                                        this._cached = null;
                                        return null;
                                }

                                this._cached = loaded;
                                this._cachedLastWriteUtc = currentWriteUtc;
                                return loaded;
                        }
                        catch (Exception ex) when (ex is IOException or JsonException)
                        {
                                // Tolerate concurrent atomic writes by ScreenServer and retry on the next sync cycle.
                                return null;
                        }
                        finally
                        {
                                this._gate.Release();
                        }
                }

                private static string ResolveFilePath(string? configuredPath)
                {
                        // Fall back to a file adjacent to the application binary when no explicit path is configured.
                        if (!string.IsNullOrWhiteSpace(configuredPath))
                        {
                                return Path.GetFullPath(configuredPath.Trim());
                        }

                        return Path.Combine(AppContext.BaseDirectory, DEFAULT_IDENTITY_FILE_NAME);
                }
        }
}
