using Aspire.Hosting.ApplicationModel;

// Starts the Økolariet services on the developer's machine and shows them in the Aspire dashboard.
// Each service keeps its own launchSettings and appsettings. The AppHost only adds local settings on top, as environment variables.
// Projects are added by path, so the AppHost does not reference them (and does not pull in their packages).
// WithReference draws who calls whom in the dashboard's graph.
var builder = DistributedApplication.CreateBuilder(args);

// Passwords for the local SQL Server containers. Read from the AppHost's User Secrets, so they never end up in git.
var screenManagerDbPassword = builder.AddParameter("screenmanager-db-password", secret: true);
var highscoreDbPassword = builder.AddParameter("highscore-db-password", secret: true);

// Shared JWT signing key: AuthService signs tokens with it, and the editor validates them with the same key.
var jwtSigningKey = builder.AddParameter("jwt-signing-key", secret: true);

var auth = builder.AddDotnetProject("authservice", "../../services/AuthService/AuthService.API/AuthService.API.csproj")
        .WithEnvironment("Jwt__SigningKey", jwtSigningKey);

// ContentService uses LocalDB. AutoMigrateOnStartup creates the database the first time.
var content = builder.AddDotnetProject("contentservice", "../../services/ContentService/ContentService.Api/ContentService.Api.csproj")
        .WithEnvironment("Database__AutoMigrateOnStartup", "true");

// ScreenManager uses the screenmanager-db container (port 1435). AutoMigrate creates the tables.
var screenManager = builder.AddDotnetProject("screenmanager", "../../services/ScreenManagerService/ScreenManagerService.Api/ScreenManagerService.Api.csproj")
        .WithEnvironment("ConnectionStrings__ScreenManagerDatabase",
                ReferenceExpression.Create($"Server=localhost,1435;Database=ScreenManagerDb;User Id=sa;Password={screenManagerDbPassword};TrustServerCertificate=True"))
        .WithEnvironment("Database__AutoMigrate", "true");

// Highscore Hub uses the highscore-db container (port 1434). It creates its own tables on startup.
var highscore = builder.AddDotnetProject("highscore", "../../services/HighscoreService/HighscoreService.Hub.Api/HighscoreService.Hub.Api.csproj")
        .WithEnvironment("ConnectionStrings__HighscoreDatabase",
                ReferenceExpression.Create($"Server=localhost,1434;Database=OekolarietHighscores;User Id=sa;Password={highscoreDbPassword};TrustServerCertificate=True"));

builder.AddDotnetProject("editor", "../../services/EditorService/EditorService.Api/EditorService.Api.csproj")
        .WithEnvironment("Jwt__SigningKey", jwtSigningKey)
        .WithReference(auth)
        .WithReference(content)
        .WithReference(screenManager)
        .WithReference(highscore);

// The editor's web page (Blazor). It reads the Api address from its own wwwroot/appsettings.json.
builder.AddDotnetProject("editor-ui", "../../services/EditorService/EditorService.Presentation/EditorService.Presentation.csproj");

builder.AddDotnetProject("screenserver", "../../services/ScreenServer/ScreenServer.Api/ScreenServer.Api.csproj")
        .WithReference(screenManager);

builder.Build().Run();
