# Running everything locally with Aspire

The AppHost starts all services on your machine and shows them in the Aspire dashboard
(logs, traces and metrics). It is for local development only. The servers (vm1/vm2) do not use it.

## 1. Prerequisites
- .NET 11 SDK
- Docker Desktop (running)
- Visual Studio (LocalDB comes with it, used by ContentService)

## 2. Start the databases (once per session)
Only the database containers are started. The services themselves are started by Aspire.

```
docker network create microservices-net        (only the first time)

cd src/services/EditorService
docker compose up -d editor-db

cd ../ScreenManagerService
docker compose up -d screenmanager-db

cd ../HighscoreService
docker compose up -d highscore-db
```

ContentService (LocalDB), AuthService and HighscoreService.Screen (SQLite) need no container.

## 3. User Secrets (once)
Run from `src/Aspire/Oekolariet.AppHost`. The values are the local defaults from the compose files
and the dev JWT key from the services' appsettings.Development.json. Never use them on a server.

```
dotnet user-secrets set "Parameters:screenmanager-db-password" "<SCREENMANAGER_DB_PASSWORD default from its docker-compose.yml>"
dotnet user-secrets set "Parameters:highscore-db-password" "<HIGHSCORE_DB_PASSWORD default from its docker-compose.yml>"
dotnet user-secrets set "Parameters:jwt-signing-key" "<Jwt:SigningKey from HighscoreService.Hub.Api/appsettings.Development.json>"
```

EditorService.Api also needs `ConnectionStrings:EditorDb` in its own User Secrets,
pointing to `localhost,1433` with the password from `src/services/EditorService/.env`.

## 4. Start
1. Set **Oekolariet.AppHost** as startup project.
2. Start with **Ctrl+F5** (without debugger). With F5, Visual Studio stops on every exception in every service.
3. The dashboard opens in the browser. Open the editor from the link next to **editor-ui**.

## Good to know
- **Editor UI calls the API on https (port 7274).** Under Aspire the editor API redirects http to https,
  and the browser blocks that redirect (CORS). If you run editor-api via Docker Compose instead, change
  `EditorApi:BaseUrl` in `EditorService.Presentation/wwwroot/appsettings.Development.json` back to `http://localhost:5187/`.
- **OpenTelemetry** is only switched on when `OTEL_EXPORTER_OTLP_ENDPOINT` is set. Aspire sets it automatically,
  so every service shows up under Traces, Structured logs and Metrics. Nothing changes on the servers.
- **Browser Link / WebSocket errors** in the browser console come from Visual Studio and can be ignored.
- **Stopping:** stop the AppHost (Shift+F5) and stop the database containers in Docker Desktop. The data is kept.