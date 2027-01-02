using System.Collections.Immutable;
using CommunityToolkit.Aspire.Hosting.Dapr;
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

// "http" profile only: behind the local gateway, like in Docker. Without an https address there is no https redirect.
// AutoMigrate creates auth.db's tables the first time, like in Docker.
var auth = builder.AddDotnetProject("authservice", "../../services/AuthService/AuthService.API/AuthService.API.csproj",
                configure: options => options.LaunchProfileName = "http")
        .WithEnvironment("Jwt__SigningKey", jwtSigningKey)
        .WithEnvironment("Database__AutoMigrate", "true");

// Dapr files shared by both ContentService nodes. The local pubsub file points to Redis on localhost.
var contentDaprResources = ImmutableHashSet.Create("../../services/ContentService/dapr/components-local");
var contentDaprConfig = "../../services/ContentService/dapr/config.yaml";

// ContentService node 1. Uses LocalDB, and is the node the editor talks to.
var content = builder.AddDotnetProject("contentservice", "../../services/ContentService/ContentService.Api/ContentService.Api.csproj")
        .WithEnvironment("Database__AutoMigrateOnStartup", "true")
        .WithEnvironment("ContentStorage__StorageNodeId", "node-1")
        .WithEnvironment("ConnectionStrings__ContentDatabase",
        @"Server=(localdb)\mssqllocaldb;Database=OekolarietContentService;Trusted_Connection=True;TrustServerCertificate=True")
        .WithDaprSidecar(new DaprSidecarOptions
        {
                AppId = "contentservice-node-1",
                ResourcesPaths = contentDaprResources,
                Config = contentDaprConfig,
                DaprMaxBodySize = "16Mi"
        });

// ContentService node 2. Same code, but with its own port and its own database.
builder.AddDotnetProject("contentservice-node-2", "../../services/ContentService/ContentService.Api/ContentService.Api.csproj",
                configure: options => options.ExcludeLaunchProfile = true)
        .WithHttpEndpoint(port: 5102, name: "http")
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
        .WithEnvironment("Database__AutoMigrateOnStartup", "true")
        .WithEnvironment("ContentStorage__StorageNodeId", "node-2")
        .WithEnvironment("ConnectionStrings__ContentDatabase",
                @"Server=(localdb)\mssqllocaldb;Database=OekolarietContentServiceNode2;Trusted_Connection=True;TrustServerCertificate=True")
        .WithDaprSidecar(new DaprSidecarOptions
        {
                AppId = "contentservice-node-2",
                ResourcesPaths = contentDaprResources,
                Config = contentDaprConfig,
                DaprMaxBodySize = "16Mi"
        });

// ScreenManager uses the screenmanager-db container (port 1435). AutoMigrate creates the tables.
var screenManager = builder.AddDotnetProject("screenmanager", "../../services/ScreenManagerService/ScreenManagerService.Api/ScreenManagerService.Api.csproj")
        .WithEnvironment("ConnectionStrings__ScreenManagerDatabase",
                ReferenceExpression.Create($"Server=localhost,1435;Database=ScreenManagerDb;User Id=sa;Password={screenManagerDbPassword};TrustServerCertificate=True"))
        .WithEnvironment("Database__AutoMigrate", "true");

// Highscore Hub uses the highscore-db container (port 1434). It creates its own tables on startup.
var highscore = builder.AddDotnetProject("highscore", "../../services/HighscoreService/HighscoreService.Hub.Api/HighscoreService.Hub.Api.csproj")
        .WithEnvironment("ConnectionStrings__HighscoreDatabase",
                ReferenceExpression.Create($"Server=localhost,1434;Database=OekolarietHighscores;User Id=sa;Password={highscoreDbPassword};TrustServerCertificate=True"));

// "http" profile only: behind the local gateway, like in Docker. Without an https address there is no https redirect.
// AutoMigrate brings the local editor database up to date with the newest migrations on startup.
var editor = builder.AddDotnetProject("editor", "../../services/EditorService/EditorService.Api/EditorService.Api.csproj",
                configure: options => options.LaunchProfileName = "http")
        .WithEnvironment("Jwt__SigningKey", jwtSigningKey)
        .WithEnvironment("Database__AutoMigrate", "true")
        .WithReference(auth)
        .WithReference(content)
        .WithReference(screenManager)
        .WithReference(highscore);

// Local gateway: does what local-gateway.conf (nginx) does in Docker and on the servers.
// Login and the editor share one address, so the auth cookie and /api/auth work like in production.
// Only used when running the AppHost locally; staging and production are not affected.
builder.AddYarp("gateway")
        .WithHostPort(5190)
        .WithConfiguration(yarp =>
        {
                yarp.AddRoute("/api/auth/{**catch-all}", auth);
                yarp.AddRoute("/api/accounts/{**catch-all}", auth);
                yarp.AddRoute("{**catch-all}", editor);
        })
        .WithReference(auth)
        .WithReference(editor);

// Highscore ved skærmen: gemmer scores lokalt og synkroniserer med hub'en.
var highscoreScreen = builder.AddDotnetProject("highscore-screen", "../../services/HighscoreService/HighscoreService.Screen.Api/HighscoreService.Screen.Api.csproj")
        .WithEnvironment("ScreenSync__NodeId", "oekolariet-screen-01")
        .WithEnvironment("ScreenSync__CentralHubBaseUrl", "http://localhost:61692")
        .WithEnvironment("ScreenSync__AdvertisedBaseUrl", "http://localhost:61690")
        .WithEnvironment("ScreenSync__ApiPort", "61690")
        .WithEnvironment("ScreenSync__EnableUdpDiscovery", "false")
        .WithEnvironment("ScreenSync__IdentityFilePath",
                Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "../../services/ScreenServer/ScreenServer.Api/data/screen-manager-identity.json")))
        .WithReference(highscore);

builder.AddDotnetProject("screenserver", "../../services/ScreenServer/ScreenServer.Api/ScreenServer.Api.csproj")
        .WithReference(screenManager);

builder.Build().Run();
