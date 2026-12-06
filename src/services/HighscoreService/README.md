# HighscoreService

**HighscoreService** is the distributed score persistence, rolling leaderboard, offline synchronization, and exhibition analytics service for the Økolariet Interactive Exhibition Platform.

It uses **Clean Architecture** and runs as a two-tier topology: a central **Hub** (`HighscoreService.Hub.Api` + SQL Server) acting as the permanent source of truth and analytics engine, paired with co-located **Screen** nodes (`HighscoreService.Screen.Api` + SQLite) on exhibition kiosks so gameplay never stalls during network outages.

---

## 1. Overall Idea & Architecture

### Layer Structure

- **`HighscoreService.Domain`** — Core entities (`HighscoreEntity`, `HighscoreItemThrow`, `GameDeletionTombstone`, `ScreenRegistration`), specifications (`HighscoreSpecification`), value objects (`MacAddress`), validation bounds (`DomainConstants`), and domain exceptions.
- **`HighscoreService.Facade`** — CQS command records (`RecordHighscoreCommand`, `ApplySyncBatchCommand`, `DeleteHighscoreCommand`, `DeleteGameHighscoresCommand`) and transport DTOs (`HighscoreDto`, `ItemThrowDto`, `HighscoreQueryDto`, `GameDeletionTombstoneDto`).
- **`HighscoreService.Application`** — Command/query handlers (`RecordHighscoreCommandHandler`, `QueryHighscoresHandler`, `GameAnalyticsQueryHandler`, `TopRankSummaryQueryHandler`, `HighscoreStatisticsQueryHandler`), pure calculators (`GameAnalyticsCalculator`, `HighscoreStatisticsCalculator`), JSON item-throw codec (`HighscoreItemThrowCodec`), and store interfaces.
- **`HighscoreService.Hub.Infrastructure`** — SQL Server + EF Core persistence (`HubHighscoreDbContext`), monotonic sequence allocation (`HighscoreSyncSequence`), PII-free analytics projections (`HubStatisticsStore`), and Hub sync ingest (`HubSyncIngestStore`).
- **`HighscoreService.Screen.Infrastructure`** — SQLite + EF Core persistence (`ScreenHighscoreDbContext`) with UTC-tick converters, `PRAGMA auto_vacuum=INCREMENTAL`, process-wide write serialization (`HighscoreWriteGate`), transactional outbox (`ScreenOutboxEntry`), UDP LAN peer discovery, and background Hub/peer synchronization (`HighscoreScreenSyncWorker`).
- **`HighscoreService.Hub.Api`** — Central Minimal API host exposing public leaderboards, authenticated score ingestion, sync batch/delta endpoints, screen enrollment/approval, game deletion, and exhibition analytics.
- **`HighscoreService.Screen.Api`** — Lightweight LAN-only Minimal API host co-located on each exhibition screen (`ScreenServer` fails over to it when the Hub is unreachable).
- **`HighscoreService.Sdk`** — Resilient `.NET` HTTP client (`HighscoreServiceClient`) with Hub-first failover to local Screen, client-side UUIDv7 idempotency, and optional server-to-server `X-Internal-Api-Key` attachment (isolated to primary Hub requests only).

---

## 2. Communication & Synchronization Model

```text
  ScreenServer / Kiosk
         │
         │  1. Primary: HighscoreHubProxyBaseUrl (short timeout via HighscoreService.Sdk)
         ├──────────────────────────────────────────────────────────► HighscoreService.Hub.Api
         │                                                                 (SQL Server — permanent history)
         │  2. Failover on timeout / 5xx                                         ▲
         ▼                                                                       │
  HighscoreService.Screen.Api ─── Outbox Push + Delta Pull + Tombstones ─────────┘
         ▲                        (HighscoreScreenSyncWorker)
         │
         └─── UDP LAN Peer Discovery (:47890) + Peer Delta Pull (when Hub is down)
```

### Hub vs. Screen Responsibilities

- **Hub (`HighscoreService.Hub.Api`):** Permanent SQL Server authority. **Highscores are never deleted from the Hub by time**—the 3-hour (or caller-specified) leaderboard window is strictly a query/ranking filter so historical data stays intact for `EditorService` statistics.
- **Screen (`HighscoreService.Screen.Api`):** Unauthenticated local LAN node backed by SQLite. Queues every local write in `HighscoreOutbox`, pushes batches to the Hub, pulls Hub/peer deltas using watermarks, honors `GameDeletionTombstone`s so deleted games never resurrect after an outage, and prunes already-synced entries older than `ScreenSync:RetentionDays` (default `7`).

---

## 3. Key Architectural Decisions & Trade-Offs

1. **Client-Side UUIDv7 & `PlayedAtUtc` Idempotency (`HighscoreServiceClient.RecordAsync`):**
   - *Decision:* `HighscoreServiceClient` generates `Id` (UUIDv7) and `PlayedAtUtc` before the first Hub attempt rather than waiting for the server.
   - *Gain:* Retries and Hub-to-Screen failovers are strictly idempotent (`AddIdempotentAsync` deduplicates by `Id`) and preserve true play order even if synced hours later.
   - *Loss:* Relies on screen host clocks being reasonably synchronized via LAN NTP.

2. **Bounded At-Time Rolling Ranking & Newest-Tie Rule (`ComputeRollingRankAsync`):**
   - *Decision:* When a named, non-timed-out play is recorded, its `RankingAtTimeOfScoring` is evaluated against `[PlayedAtUtc - RollingWindowHours, PlayedAtUtc]` (bounded on both ends), and equal scores break ties in favor of the newer play (`e.PlayedAtUtc > entity.PlayedAtUtc`).
   - *Gain:* Statistics accurately answer *"how many players reached 1st place at the time they played?"* and *"how many missed Top N?"* even with customizable per-game `RollingWindowHours` (default `3`) or delayed offline syncs; if everyone achieves the top score, newer players still reach 1st place so `EditorService` can detect games that are too easy.
   - *Loss:* `RankingAtTimeOfScoring` reflects the snapshot at play time rather than being recalculated globally when later scores arrive.

3. **Negative Scores & Per-Item Throws Stored as `ItemThrowsJson`:**
   - *Decision:* `HighscoreEntity` allows negative scores (`-100_000..10_000_000`, e.g. `-10` per wrong waste throw) and carries `ItemThrows` (`{ ItemId, Correct, Wrong }`), persisted as a nullable JSON column (`ItemThrowsJson`) via `HighscoreItemThrowCodec` rather than a separate normalized `HighscoreItemThrows` table.
   - *Gain:* Zero FK joins, no `.Include()` omissions on sync queries, no SQLite pruning FK failures, and clean single-query projections for analytics. Both Hub and Screen run an idempotent `EnsureSchemaUpgradesAsync` column check after `EnsureCreatedAsync()` so existing Docker volumes upgrade without migrations.
   - *Loss:* Individual `ItemId` rows cannot be indexed directly in SQL (aggregated in-memory on single-game analytics queries instead).

4. **Dumb Service Design & Separate Dynamic Top-`N` Endpoint:**
   - *Decision:* `HighscoreService` accepts caller-supplied `RollingWindowHours` on `RecordAsync`, `LastHours` on `QueryAsync`, `MaxScore` on `GET /api/v1/highscores/games/{gameId}/statistics`, and arbitrary `topN` on `GET /api/v1/highscores/games/{gameId}/statistics/top/{topN}`. Negative scores are included in Top 10 rankings without hidden filtering, and `HubStatisticsStore` projects PII-free records so player names and MAC addresses never leave SQL Server during analytics queries.
   - *Gain:* `EditorService` owns display/difficulty rules while `HighscoreService` stays stateless, privacy-safe, and free of hardcoded scoreboard cutoffs (`topN`).

5. **Dual Bearer Routing + `X-Internal-Api-Key` & Temporary Staging Fallback (`HubAuthSetup`):**
   - *Decision:* `HubBearerSelector` routes `Bearer scr_*` to `ScreenTokenAuthenticationHandler` (SQL hash lookup), `X-Internal-Api-Key` to `InternalApiKeyAuthenticationHandler` (constant-time check), and all other `Bearer` tokens to `JwtBearer`. `InternalServiceAuth:AllowUnauthenticatedEditorFallback` temporarily permits unauthenticated requests (while logging a security `WARNING` and `#warning` compiler reminder) on `EditorService`-facing statistics and game-delete endpoints until `EditorService` login/keys are wired.
   - *Gain:* `EditorService` stays unblocked during pre-auth integration, while explicit invalid tokens/keys still strictly fail with `401 Unauthorized` and other protected Hub endpoints remain locked down.
   - *Loss:* Must set `InternalServiceAuth:AllowUnauthenticatedEditorFallback = false` and configure `InternalServiceAuth:EditorServiceApiKey` before production deployment.

---

## 4. Setting Up & Running HighscoreService

### Option A: Docker Compose

From `src/services/HighscoreService/`:

- **Central Hub + SQL Server:**
  ```bash
  docker compose -f docker-compose.hub.yml up -d --build
  ```
- **Screen Node (SQLite + LAN UDP Discovery):**
  ```bash
  docker compose -f docker-compose.screen.yml up -d --build
  ```

### Option B: Standalone Local Run

```bash
dotnet run --project src/services/HighscoreService/HighscoreService.Hub.Api/HighscoreService.Hub.Api.csproj
dotnet run --project src/services/HighscoreService/HighscoreService.Screen.Api/HighscoreService.Screen.Api.csproj
```

Key configuration sections in `appsettings.json`:

| Setting | Purpose | Default |
| :--- | :--- | :--- |
| `ConnectionStrings:HighscoreDatabase` | SQL Server (Hub) or SQLite file path (Screen) | Local DB |
| `HighscoreRanking:RollingRankingWindowHours` | Fallback rolling window (hours) when `RollingWindowHours` is omitted | `3` |
| `HighscoreRanking:DefaultLeaderboardWindowHours` | Fallback leaderboard window (hours) when `LastHours`/`From`/`To` are omitted | `3` |
| `Jwt:SigningKey` / `Issuer` / `Audience` | Symmetric HS256 JWT validation shared with `AuthService` | Dev key in Development |
| `InternalServiceAuth:EditorServiceApiKey` | Shared secret accepted in `X-Internal-Api-Key` for `EditorService` calls | `""` |
| `InternalServiceAuth:AllowUnauthenticatedEditorFallback` | Temporary pre-auth bypass with warning log on EditorService endpoints | `true` |
| `ScreenSync:CentralHubBaseUrl` / `RetentionDays` | Hub sync target and local SQLite retention pruning window | `null` / `7` days |

---

## 5. Consuming HighscoreService with `HighscoreService.Sdk`

Register `IHighscoreServiceClient` in `Program.cs`:

```csharp
builder.Services.AddHighscoreServiceClient(new HighscoreServiceClientOptions
{
        PrimaryBaseAddress = new Uri("https://hub.example.com/highscore"),
        FallbackBaseAddress = new Uri("http://localhost:5281"), // optional for kiosks
        InternalApiKey = builder.Configuration["Highscore:InternalApiKey"] // server-to-server only; never in Blazor WASM
});
```

Available methods on `IHighscoreServiceClient`:
- `RecordAsync(RecordHighscoreRequest)` — Idempotent write with Hub-to-Screen failover, negative scores, `ItemThrows`, and optional `RollingWindowHours`.
- `QueryAsync(HighscoreQueryRequest)` — Filtered, paged leaderboard query with failover (`LastHours`, `FromUtc`, `ToUtc`, `PageSize`).
- `GetStatisticsAsync(HighscoreQueryRequest)` — Full-exhibition report (Hub-only).
- `GetGameAnalyticsAsync(Guid gameId, GameAnalyticsQueryRequest)` — Single-game numeric analytics (10 intervals `0..maxScore`, per-`ItemId` stats, age groups; Hub-only).
- `GetTopRankSummaryAsync(Guid gameId, int topN, TopRankSummaryQueryRequest?)` — Dynamic Top-`N` inclusion/miss & 1st-place percentages (Hub-only).
- `DeleteByIdAsync(Guid)` / `DeleteByGameIdAsync(Guid)` — Soft-deletes + tombstone creation (Hub-only).

---

## 6. HTTP Endpoint Overview (`/api/v1`)

| Host | Method & Route | Auth Policy | Purpose |
| :--- | :--- | :--- | :--- |
| **Hub & Screen** | `GET /api/v1/health` | Anonymous | Health/role probe (`Hub` or `Screen`) |
| | `POST /api/v1/highscores` | Hub: `ScreenOrUser` / Screen: LAN | Record play (`Score`, optional `ItemThrows`, `RollingWindowHours`) |
| | `GET /api/v1/highscores` | Anonymous | Query paged leaderboard (`LastHours`, `Page`, `PageSize`) |
| | `POST /api/v1/highscores/query` | Anonymous | Complex specification leaderboard query |
| | `DELETE /api/v1/highscores/{id:guid}` | Hub: `HubAdmin` / Screen: LAN | Soft-delete single highscore entry |
| | `DELETE /api/v1/highscores/games/{gameId:guid}` | Hub: `DeleteGameHighscores` / Screen: LAN | Soft-delete all entries for a game and emit sync tombstone |
| **Hub Only** | `GET/POST /api/v1/highscores/statistics` | `ScreenOrUser` | Exhibition-wide analytics report |
| | `GET /api/v1/highscores/games/{gameId:guid}/statistics` | `GameStatisticsRead` | Single-game numeric analytics (`from`, `to`, `minAge`, `maxAge`, `maxScore`) |
| | `GET /api/v1/highscores/games/{gameId:guid}/statistics/top/{topN:int}` | `GameStatisticsRead` | Dynamic Top-`N` scoreboard & 1st-place percentages |
| | `POST /api/v1/highscores/sync/batch` | `ScreenOnly` | Ingest outbox batches from Screen nodes |
| | `GET /api/v1/highscores/sync/delta` & `/tombstones` | `ScreenOnly` | Pull incremental changes and game deletion tombstones |
| | `POST /api/v1/screens/enroll` | Anonymous (rate-limited) | Zero-touch screen enrollment (`Pending`) |
| | `GET / POST /api/v1/screens/...` | `HubAdmin` | List, approve, or revoke screen registrations |
| **Screen Only** | `GET /api/v1/highscores/sync/delta` | LAN | Serve local deltas to peer screens when Hub is unreachable |

