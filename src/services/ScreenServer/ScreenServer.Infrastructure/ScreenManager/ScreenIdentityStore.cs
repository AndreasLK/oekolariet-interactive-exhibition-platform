namespace ScreenServer.Infrastructure.ScreenManager;

using System.Text.Json;
using Microsoft.Extensions.Options;
using ScreenServer.Application.Interfaces.ScreenManager;
using ScreenServer.Application.Options;
using ScreenServer.Domain.Common;
using ScreenServer.Domain.Entities;

/// <summary>
/// Atomically persists and loads the Screen Manager enrollment identity and one-time bearer secret.
/// </summary>
public sealed class ScreenIdentityStore : IScreenIdentityStore
{
        /// <summary>
        /// Pretty-printed web JSON options for <c>screen-manager-identity.json</c> so operators can inspect ScreenId if needed.
        /// </summary>
        private static readonly JsonSerializerOptions JSON_OPTIONS = new(defaults: JsonSerializerDefaults.Web)
        {
                WriteIndented = true
        };

        /// <summary>
        /// Serializes concurrent reads and atomic writes of the persisted screen credentials file.
        /// </summary>
        private readonly SemaphoreSlim _ioLock = new(initialCount: 1, maxCount: 1);
        private readonly IOptions<ScreenServerOptions> _options;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenIdentityStore"/>.
        /// </summary>
        /// <param name="options">Screen Server options supplying the persistent data directory.</param>
        public ScreenIdentityStore(IOptions<ScreenServerOptions> options)
        {
                ArgumentNullException.ThrowIfNull(argument: options);
                this._options = options;
        }

        /// <inheritdoc />
        public async Task<ScreenManagerIdentity?> LoadAsync(CancellationToken cancellationToken)
        {
                await this._ioLock.WaitAsync(cancellationToken: cancellationToken);

                try
                {
                        string path = this.GetIdentityFilePath();

                        if (!File.Exists(path: path))
                        {
                                return null;
                        }

                        string json = await File.ReadAllTextAsync(path: path, cancellationToken: cancellationToken);
                        return JsonSerializer.Deserialize<ScreenManagerIdentity>(json: json, options: JSON_OPTIONS);
                }
                finally
                {
                        this._ioLock.Release();
                }
        }

        /// <inheritdoc />
        public async Task SaveAsync(ScreenManagerIdentity identity, CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: identity);

                await this._ioLock.WaitAsync(cancellationToken: cancellationToken);

                try
                {
                        string root = Path.GetFullPath(path: this._options.Value.DataDirectory);
                        Directory.CreateDirectory(path: root);

                        string tempPath = Path.Combine(path1: root, path2: ScreenServerConstants.SCREEN_IDENTITY_TEMP_FILE_NAME);
                        string targetPath = this.GetIdentityFilePath();
                        string json = JsonSerializer.Serialize(value: identity, options: JSON_OPTIONS);

                        // Write to temp and move atomically so a crash never truncates the one-time enrollment secret.
                        await File.WriteAllTextAsync(path: tempPath, contents: json, cancellationToken: cancellationToken);
                        File.Move(sourceFileName: tempPath, destFileName: targetPath, overwrite: true);
                }
                finally
                {
                        this._ioLock.Release();
                }
        }

        /// <summary>
        /// Resolves the full disk path for <c>screen-manager-identity.json</c>.
        /// </summary>
        /// <returns>Absolute path to the persisted identity JSON file.</returns>
        private string GetIdentityFilePath() =>
                Path.Combine(
                        path1: Path.GetFullPath(path: this._options.Value.DataDirectory),
                        path2: ScreenServerConstants.SCREEN_IDENTITY_FILE_NAME);
}

