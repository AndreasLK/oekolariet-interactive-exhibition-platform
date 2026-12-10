# Oekolariet.ExhibitionPlatform

Interactive exhibition platform for Økolariet (Editor, ContentService, ScreenManager, HighscoreService, AuthService, and Kiosk ScreenServer).

---

## Local Full-Stack Fallback (Idiot-Proof Quick Start)

If the remote server is down (or you want to demo/develop completely offline), you can run the **entire platform locally in Docker** with one command — no manual database setup, no User Secrets, and no external server dependencies.

### Step 1: Prerequisites
1. Install and **open [Docker Desktop](https://www.docker.com/products/docker-desktop/)**.
2. Wait until the whale icon / Docker Desktop says **Engine running**.

### Step 2: Start Everything (One Command)
Open **PowerShell** in the repository root folder and run:

```powershell
.\start-local.ps1
```

> **If Windows blocks `.ps1` scripts** with an "execution of scripts is disabled" error, run this instead:
> ```powershell
> powershell -ExecutionPolicy Bypass -File .\start-local.ps1
> ```

- **First run** takes ~3–5 minutes because Docker downloads the base images and builds all services locally.
- **Every run after that** works **100% offline** and starts in a few seconds with:
  ```powershell
  .\start-local.ps1 -NoBuild -OpenBrowser
  ```

When you see **`Local Økolariet Exhibition Platform is UP!`**, everything is ready — databases are migrated, the local admin account is created, and both local kiosks (`Local Kiosk 01` and `Local Kiosk 02`) are already approved and online.

---

### Step 3: Open the UIs & Use the Platform

1. **Open the Editor**: go to **http://localhost:5187**
   - Sign in with the default local admin account:
     - **Brugernavn (Username):** `admin`
     - **Adgangskode (Password):** `LocalAdmin123!`
2. **Create a game & upload images**:
   - Create a Sorting Game, add categories/items, and upload images from your computer (stored in local `ContentService` at `http://localhost:5101`).
3. **Publish to both local kiosks**:
   - Click **`Udgiv spil`** in the Editor header.
   - Check **`Local Kiosk 01`** and **`Local Kiosk 02`** (both are already approved and `Online`) and click **`Udgiv på 2 skærme`**.
4. **Play & verify live multi-screen sync**:
   - Open **Kiosk 01**: **http://localhost:5295**
   - Open **Kiosk 02**: **http://localhost:5296**
   - Play a round on Kiosk 01 — your score automatically syncs to Kiosk 02's leaderboard!

---

### All Local URLs

| Service | URL | Notes |
| --- | --- | --- |
| **Editor UI & API** | http://localhost:5187 | Login: `admin` / `LocalAdmin123!` |
| **Local Kiosk 01** | http://localhost:5295 | Auto-approved exhibition screen #1 |
| **Local Kiosk 02** | http://localhost:5296 | Auto-approved exhibition screen #2 (syncs scores with Kiosk 01) |
| **ContentService API** | http://localhost:5101 | Image storage, previews & publish bundles |
| **ScreenManager API** | http://localhost:5290 | Screen registry & command queue |
| **Highscore Hub API** | http://localhost:5280 | Central leaderboard & statistics |
| **Highscore Screen Nodes** | http://localhost:5281, http://localhost:5282 | Local SQLite offline failover nodes |
| **AuthService API** | http://localhost:5162 | Authentication & accounts (proxied via `localhost:5187/api/auth`) |

---

### Stop, Reset, or Inspect Logs

- **Stop everything (keep your local games, images, and scores):**
  ```powershell
  docker compose down
  ```
- **Stop everything and wipe all local data for a completely clean demo:**
  ```powershell
  docker compose down -v
  ```
- **Check if all containers are running:**
  ```powershell
  docker compose ps
  ```
- **View live logs for a specific service** (e.g. `editorservice`, `contentservice`, `screen-server`):
  ```powershell
  docker compose logs -f editorservice
  ```
