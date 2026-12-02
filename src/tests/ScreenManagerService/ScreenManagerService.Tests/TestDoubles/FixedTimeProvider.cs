namespace ScreenManagerService.Tests.TestDoubles;

/// <summary>
/// Deterministic <see cref="TimeProvider"/> for unit and integration tests.
/// </summary>
public sealed class FixedTimeProvider : TimeProvider
{
        private DateTimeOffset _utcNow;

        /// <summary>
        /// Initializes a new instance of <see cref="FixedTimeProvider"/>.
        /// </summary>
        public FixedTimeProvider(DateTimeOffset? initialUtcNow = null)
        {
                this._utcNow = initialUtcNow ?? new DateTimeOffset(year: 2026, month: 11, day: 28, hour: 12, minute: 0, second: 0, offset: TimeSpan.Zero);
        }

        /// <inheritdoc/>
        public override DateTimeOffset GetUtcNow()
        {
                return this._utcNow;
        }

        /// <summary>Advances the current UTC time by <paramref name="delta"/>.</summary>
        public void Advance(TimeSpan delta)
        {
                this._utcNow = this._utcNow.Add(timeSpan: delta);
        }

        /// <summary>Sets the current UTC time explicitly.</summary>
        public void SetUtcNow(DateTimeOffset utcNow)
        {
                this._utcNow = utcNow;
        }
}

