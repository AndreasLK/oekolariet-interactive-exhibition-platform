# Oekolariet.ExhibitionPlatform

Interactive exhibition platform for Økolariet (Editor, ContentService, ScreenManager, HighscoreService, AuthService, and Kiosk ScreenServer).

## Local Full-Stack Fallback (One Command)

You can run the **entire platform locally in Docker** with zero manual database setup, user secrets, or server dependencies — useful for offline development or as an instant demo fallback if the remote server is unavailable.

### Prerequisites
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) running.

### Start Everything Locally

From the repository root in PowerShell:

```powershell
.\start-local.ps1
```

What this does automatically:
1. Builds and starts a single shared SQL Server 2022 container (`local-mssql`, capped at 768 MB RAM) plus all 7 services via the root [docker-compose.yml](docker-compose.yml).
2. Auto-migrates every database on startup (`OekolarietContentService`, `EditorDb`, `ScreenManagerDb`, `OekolarietHighscores`, and SQLite for AuthService + local Highscore Screen node).
3. Wires `EditorService` so server-side calls reach `ContentService` inside Docker while the browser Blazor UI reaches `ContentService` at `http://localhost:5101/`.
4. Waits for every service health endpoint to pass and **auto-approves `Local Kiosk 01`** in `ScreenManagerService`, so you can immediately create a game in the Editor, upload images, and publish to `Local Kiosk 01`.

Useful flags:
- **Fast restart (skip rebuild, works 100% offline once built once)**:
  ```powershell
  .\start-local.ps1 -NoBuild
  ```
- **Start and open Editor + Kiosk in your browser**:
  ```powershell
  .\start-local.ps1 -NoBuild -OpenBrowser
  ```

### Local URLs

| Service | URL |
| --- | --- |
| **Editor UI & API** | http://localhost:5187 (default local login: `admin` / `LocalAdmin123!`) |
| **Kiosk 01 (ScreenServer)** | http://localhost:5295 |
| **Kiosk 02 (ScreenServer)** | http://localhost:5296 |
| **ContentService API** | http://localhost:5101 |
| **ScreenManager API** | http://localhost:5290 |
| **Highscore Hub API** | http://localhost:5280 |
| **Highscore Screen Nodes** | http://localhost:5281, http://localhost:5282 |
| **AuthService API** | http://localhost:5162 |

### Stop or Reset

- Stop containers while keeping local games, images, and scores:
  ```powershell
  docker compose down
  ```
- Stop containers and wipe all local databases/uploads for a clean slate:
  ```powershell
  docker compose down -v
  ```
