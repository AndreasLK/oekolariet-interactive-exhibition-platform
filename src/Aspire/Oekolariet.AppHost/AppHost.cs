// Starts the Økolariet services on the developer's machine and shows them in the Aspire dashboard.
// Overview only: each service keeps its own launchSettings and appsettings, so nothing changes in how they work.
// Projects are added by path, so the AppHost does not reference them (and does not pull in their packages).
// WithReference draws who calls whom in the dashboard's graph.
var builder = DistributedApplication.CreateBuilder(args);

var auth = builder.AddDotnetProject("authservice", "../../services/AuthService/AuthService.API/AuthService.API.csproj");

var content = builder.AddDotnetProject("contentservice", "../../services/ContentService/ContentService.Api/ContentService.Api.csproj");

var screenManager = builder.AddDotnetProject("screenmanager", "../../services/ScreenManagerService/ScreenManagerService.Api/ScreenManagerService.Api.csproj");

var highscore = builder.AddDotnetProject("highscore", "../../services/HighscoreService/HighscoreService.Hub.Api/HighscoreService.Hub.Api.csproj");

builder.AddDotnetProject("editor", "../../services/EditorService/EditorService.Api/EditorService.Api.csproj")
        .WithReference(auth)
        .WithReference(content)
        .WithReference(screenManager)
        .WithReference(highscore);

// The editor's web page (Blazor). It reads the Api address from its own wwwroot/appsettings.json.
builder.AddDotnetProject("editor-ui", "../../services/EditorService/EditorService.Presentation/EditorService.Presentation.csproj");

builder.AddDotnetProject("screenserver", "../../services/ScreenServer/ScreenServer.Api/ScreenServer.Api.csproj")
        .WithReference(screenManager);

builder.Build().Run();
