# ScreenServer

**ScreenServer** is the edge kiosk host and offline-resilient runtime for physical exhibition screens in the Økolariet Interactive Exhibition Platform.

It runs directly on (or beside) each exhibition screen, serves the pure Blazor WebAssembly kiosk UI (**`ScreenServer.Kiosk`**), keeps the active exhibition UI package and its images cached locally on disk, enrolls and heartbeats with **`ScreenManagerService`**, and routes player scores/leaderboards through **`HighscoreService`** with automatic failover to a local screen database when the central hub is unreachable.

---

## 1. Overall Idea & Architecture

### Why `ScreenServer` Exists

An exhibition screen must keep working even if the museum's Wi-Fi, central servers, or `ContentService` go down mid-day. To guarantee uninterrupted visitor experiences:

- **Offline-first local cache:** Incoming UI bundles are SHA-256 verified, staged on disk with all referenced images downloaded locally, and swapped atomically—so the kiosk UI never fetches images directly from `ContentService` at runtime.
- **Guest-session protection:** While a visitor is actively playing, non-forced UI updates are staged as *pending* and only activate once the guest finishes (unless an operator triggers a **Force Push**).
- **Automatic Highscore failover:** Score submissions and leaderboard queries target the central `HighscoreService.Hub` first, then automatically fail over (with cooldown circuit-breaking) to the co-located `HighscoreService.Screen` container.
- **Dumb edge proxy (no business logic or fake defaults):** `ScreenServer` never computes game statistics, clamps negative scores to `0`, fabricates omitted player ages (`null` stays `null`), or overrides `EditorService`-supplied `rollingWindowHours` / `topN` values. It forwards Kiosk payloads straight through to `HighscoreService` and only sanitizes profanity/control characters on display names.
- **Pure C# / Blazor WASM Kiosk:** `ScreenServer.Kiosk` is compiled as static WebAssembly files hosted by `ScreenServer.Api` and uses `ALKsPersonalUI`'s `JsonUiRenderer` with zero custom JavaScript interop.

### Layer Structure

- **`ScreenServer.Domain`** — Core entities (`ScreenBundlePackage`, `ScreenBundleAsset`, `ActivePackageSnapshot`, `ScreenManagerIdentity`), `PackageIntegrityException`, and centralized protocol/filesystem constants (`ScreenServerConstants`).
- **`ScreenServer.Facade`** — Lightweight DTO boundary (`HostCommandRequest`, `HostCommandResponse`, `GuestSessionStateRequest`, `DeployPackageResult`, `ScreenRuntimeStatus`) shared between HTTP endpoints and Application logic.
- **`ScreenServer.Application`** — Business orchestration:
  - **Screen Manager command handlers** (`ScreenCommandProcessor`, `UpdateUiCommandHandler`, `ReloadCommandHandler`) for remote pushes and idempotent command acknowledgement.
  - **Kiosk host command handlers** (`KioskCommandRouter`, `SubmitScoreCommandHandler`, `FetchLeaderboardCommandHandler`, `FetchStatsCommandHandler`, `SetGuestSessionCommandHandler`) invoked by the UI.
  - **Package & safety services** (`PackageIntegrityVerifier`, `PackageDocumentRewriter`, `DevSeedPackageLoader`, `PlayerNameSanitizer`, `LeaderboardQueryService`, `ScreenServerOptionsValidator`).
- **`ScreenServer.Infrastructure`** — Disk persistence (`LocalPackageStore`, `PackageStagingWorkspace`, `ScreenIdentityStore`), HTTP adapters (`ScreenAssetClient`, `ScreenTokenDelegatingHandler`, `HubConnectivityHandler`, `HubConnectivityState`), enrollment (`ScreenEnrollmentService`), and the background lifecycle worker (`ScreenManagerHostedWorker`).
- **`ScreenServer.Api`** — Production ASP.NET Core host: serves the hosted `ScreenServer.Kiosk` Blazor WebAssembly static files (`UseBlazorFrameworkFiles`, `MapFallbackToFile("index.html")`) alongside local Minimal API endpoints under `/api/screen/*` and `/api/v1/health`.
- **`ScreenServer.Kiosk`** — Pure C#/Razor Blazor WebAssembly frontend (`KioskPage.razor` + `KioskBackendClient`) that renders the active `ALKsPersonalUI` JSON package and communicates strictly with same-origin `ScreenServer.Api` endpoints (keeping upstream secrets off the browser).

---

## 2. Communication Model

```text
  Visitor Browser / Media Player
               │
               │  Same-Origin HTTP (Blazor WASM + /api/screen/*)
               ▼
  ┌──────────────────────────┐
  │     ScreenServer.Api     │────► Local Disk (/app/data: packages/, staging/, identity)
  │   (+ ScreenServer.Kiosk) │
  └──────┬─────────────┬─────┘
         │             │
         │             │  1. Primary: HighscoreHubProxyBaseUrl (short timeout + cooldown)
         │             ├──────────────────────────────────────────► HighscoreService.Hub
         │             │  2. Failover: LocalHighscoreBaseUrl
         │             └──────────────────────────────────────────► highscore-screen (SQLite + LAN sync)
         │
         │  Enroll / Heartbeat / Ack / Direct Push (scr_<id>.<secret> token)
         ▼
  ScreenManagerService ◄────(optional Nginx Reverse Proxy)
         │
         │  Asset binary downloads (during package staging)
         ▼
  ContentService
```

### Trust & Network Boundaries

1. **Browser (`ScreenServer.Kiosk`) ↔ `ScreenServer.Api`:** Runs strictly on the same origin (e.g., `http://localhost:5295` or `http://<hostname>.local:5295`). The browser never sees `ScreenManagerService` bearer secrets (`scr_<id>.<secret>`) or upstream URLs.
2. **`ScreenServer.Api` ↔ `ScreenManagerService`:** `ScreenManagerHostedWorker` auto-enrolls on startup using `NodeId` and `MacAddress`, persists the returned `ScreenId` + one-time `Secret` to disk, and injects `Authorization: Bearer scr_<id>.<secret>` on every heartbeat and command acknowledgement via `ScreenTokenDelegatingHandler`.
3. **`ScreenServer.Api` ↔ `HighscoreService`:** Uses `HighscoreService.Sdk` configured with both `PrimaryBaseAddress` (`HighscoreHubProxyBaseUrl`) and `FallbackBaseAddress` (`LocalHighscoreBaseUrl`), plus `HubConnectivityHandler` to trip a temporary cooldown when the central hub times out or fails.

---

## 3. Setting Up & Running ScreenServer

### Option A: Docker Compose (Recommended Edge Stack)

From `src/services/ScreenServer/`:

```bash
cp .env.example .env
docker compose up --build
```

This starts two co-located containers:
- **`highscore-screen`** (port `5281`) — Local SQLite Highscore node with LAN UDP peer discovery (`47890/udp`).
- **`screen-server`** (port `5295` → container `8080`) — `ScreenServer.Api` + hosted `ScreenServer.Kiosk` UI, persisting packages and credentials in the `screen-server-data` Docker volume.

For internal Docker testing on the shared `microservices-net` network with the Nginx reverse proxy (`reverse-proxy/nginx.conf`), use the overlay file:

```bash
docker compose -f docker-compose.yml -f docker-compose.internal.yml up -d --build
```

For full Ubuntu kiosk setup (including `avahi-daemon` `.local` mDNS hostname setup and UFW firewall rules), see [deploy/ubuntu/README.md](deploy/ubuntu/README.md).

### Option B: Standalone Local Run

From `src/services/ScreenServer/`:

```bash
dotnet run --project ScreenServer.Api/ScreenServer.Api.csproj
```

Key configuration keys in [ScreenServer.Api/appsettings.json](ScreenServer.Api/appsettings.json) (overridable via environment variables using `__`, e.g. `ScreenServer__NodeId`):

| Setting | Purpose | Default |
| :--- | :--- | :--- |
| `ScreenServer:NodeId` | Stable unique node identifier for Screen Manager enrollment | `"oekolariet-screen-01"` |
| `ScreenServer:MacAddress` | Hardware MAC address reported during enrollment & score sync | `"02:42:AC:11:00:10"` |
| `ScreenServer:ScreenName` | Human-readable kiosk display name | `"Exhibition Kiosk 01"` |
| `ScreenServer:Location` | Exhibition zone or gallery label | `"Main Gallery"` |
| `ScreenServer:AppVersion` | Application version reported in heartbeats | `"1.0.0"` |
| `ScreenServer:DataDirectory` | Directory storing `packages/`, `staging/`, and `screen-manager-identity.json` | `"data"` |
| `ScreenServer:ScreenManagerProxyBaseUrl` | Base URL for `ScreenManagerService` (direct or via reverse proxy) | `"http://localhost:5290"` |
| `ScreenServer:HighscoreHubProxyBaseUrl` | Primary central `HighscoreService.Hub` URL | `"http://localhost:5280"` |
| `ScreenServer:LocalHighscoreBaseUrl` | Local failover `HighscoreService.Screen` URL | `"http://localhost:5281"` |
| `ScreenServer:HubTimeoutSeconds` | Request timeout before failing over from Hub to local Highscore | `3` |
| `ScreenServer:HubFailureCooldownSeconds` | Cooldown after a Hub failure before probing the Hub again | `10` |
| `ScreenServer:HeartbeatIntervalSeconds` | Polling/heartbeat interval against `ScreenManagerService` | `10` |
| `ScreenServer:SeedSamplePackageOnStartup` | Seeds a built-in sample UI package if disk has no active package | `true` |
| `ScreenServer:DefaultGameId` | Fallback game GUID when a Kiosk UI command omits `gameId` | `11111111-...` |
| `ScreenServer:KioskPort` | External HTTP port reported to Screen Manager when `KioskBaseUrl` is empty | `5295` |
| `ScreenServer:KioskBaseUrl` | Optional explicit public URL (e.g. reverse proxy URL) reported in heartbeats | `null` |
| `ScreenServer:BlockedWords` | Profanity mask list used by `PlayerNameSanitizer` | Built-in array |

---

## 4. Core Lifecycles

### Enrollment & Heartbeat (`ScreenManagerHostedWorker`)
1. On startup, `ScreenManagerHostedWorker` loads any previously persisted package from `DataDirectory` (or seeds the built-in sample package if `SeedSamplePackageOnStartup` is enabled).
2. On every cycle (immediately on boot, then every `HeartbeatIntervalSeconds`), `ScreenEnrollmentService` loads `screen-manager-identity.json` or calls `POST /api/v1/screens/enroll` once to obtain `ScreenId` and `Secret`.
3. When enrolled, the worker sends a heartbeat reporting `ActiveBundleChecksum`, `AppVersion`, `KioskBaseUrl`/`KioskPort`, and `CanAcceptChanges = !IsGuestActive`.
4. Pending commands returned in the heartbeat response are passed to `ScreenCommandProcessor`, which deduplicates by `CommandId`, executes the handler, and sends an acknowledgement back to `ScreenManagerService`.

### Atomic Package Staging & Guest Deferral (`LocalPackageStore`)
1. Incoming bundles (from `UpdateUi` commands or `/api/screen/package/deploy*`) are verified by `PackageIntegrityVerifier` against `BundleChecksum`.
2. `PackageStagingWorkspace` downloads any external assets from `ContentService` (`ScreenAssetClient`), validates each binary's byte size and SHA-256 hash, and rewrites `picture.{node}.{guid}` references into `/api/screen/assets/{imageId}` URLs (`PackageDocumentRewriter`).
3. If `IsGuestActive` is `true` and `force` is `false`, the staged package is held as pending and automatically activated as soon as the guest session ends (`SetGuestActiveAsync(false)`).
4. Once activated, `active-package.txt` is swapped atomically via a temp file (`File.Move(..., overwrite: true)`), and `KioskPage.razor` detects the increased `PackageVersion` on its 3-second status poll.

### Key Design Decisions & Trade-Offs
- **Same-Origin BFF for Blazor WASM (`ScreenServer.Kiosk` → `ScreenServer.Api`):** Keeping `KioskBackendClient` strictly same-origin prevents `scr_<id>.<secret>` enrollment tokens and internal Hub proxy URLs from ever shipping to the browser, at the cost of routing kiosk actions through local host endpoints (`/api/screen/commands/dispatch`).
- **Cooldown Failover (`HubConnectivityHandler`):** When the Hub times out or returns `5xx`, `HubConnectivityState` opens a short cooldown (`HubFailureCooldownSeconds`) so subsequent visitor plays route straight to local SQLite without waiting 3 seconds per play.
- **Dumb Command Forwarding (`SubmitScoreCommandHandler` / `FetchLeaderboardCommandHandler`):** Negative scores, `{ itemId, correct, wrong }` throw lists (`ItemThrowPayloadParser`), optional `rollingWindowHours`, and optional `topN` are forwarded from the active UI JSON payload to `HighscoreService`. Omitted `playerAge` remains `null` (avoiding false `"7-12"` bracket skew), and blank names on `isTimedOut: true` plays remain `null` so abandonment analytics stay accurate.

---

## 5. HTTP Endpoint Overview

| Area | Method & Route | Purpose |
| :--- | :--- | :--- |
| **Health** | `GET /api/v1/health` | Process liveness probe returning `{ "status": "Healthy" }` |
| **Status** | `GET /api/screen/status` | Returns live enrollment, Hub offline state, package version, and guest lock status |
| **Packages** | `GET /api/screen/package/active` | Returns the active package snapshot with locally rewritten asset URLs (`no-store`) |
| | `POST /api/screen/package/deploy` | Synchronously validates, stages, and deploys a `ScreenBundlePackage` (`?force=true\|false`) |
| | `POST /api/screen/package/deploy-direct` | Direct-push endpoint for `ScreenManagerService`: returns `202 Accepted` immediately and processes asynchronously with command acknowledgement |
| **Assets** | `GET /api/screen/assets/{imageId:guid}` | Streams cached image binaries directly from the active package directory on disk |
| **Commands** | `POST /api/screen/commands/dispatch` | Executes Kiosk UI host commands (`SubmitScore`, `FetchLeaderboard`, `FetchStats`, `SetGuestSession`) |
| | `POST /api/screen/session/state` | Updates `IsGuestActive` so non-forced updates can defer cleanly during active gameplay |
| **Kiosk UI** | `GET /{*path}` | Fallback serving `ScreenServer.Kiosk` Blazor WebAssembly (`index.html`) |

