using AuthService.Infrastructure.Identity;
using AuthService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using AuthService.Application.Authentication;
using AuthService.Infrastructure.Authentication;
using AuthService.Application.Sessions;
using AuthService.Infrastructure.Persistence.Repositories;
using AuthService.Application.Accounts;
using AuthService.Infrastructure.Persistence.Transactions;
using AuthService.API.ErrorHandling;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;


// Keep the explicit bootstrap command separate from configuration arguments.
const string BOOTSTRAP_COMMAND = "--bootstrap-admin";

bool bootstrapRequested =
        args.Length == 1 && args[0] == BOOTSTRAP_COMMAND;

var builder = WebApplication.CreateBuilder(
        bootstrapRequested ? Array.Empty<string>() : args);

// OpenTelemetry: sends logs, traces and metrics to an Aspire dashboard.
// Only switched on when OTEL_EXPORTER_OTLP_ENDPOINT is set, so nothing changes where it is not set.
// The service name comes from OTEL_SERVICE_NAME.
bool hasOtlpEndpoint = !string.IsNullOrWhiteSpace(value: builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

if (hasOtlpEndpoint)
{
        builder.Logging.AddOpenTelemetry(configure: logging =>
        {
                // Shows the finished log text, not only the template.
                logging.IncludeFormattedMessage = true;
                logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
                // Traces: one per incoming request, plus the calls we make to other services.
                .WithTracing(configure: tracing => tracing
                        .AddAspNetCoreInstrumentation()
                        .AddHttpClientInstrumentation())
                // Metrics: request counts, durations and so on.
                .WithMetrics(configure: metrics => metrics
                        .AddAspNetCoreInstrumentation()
                        .AddHttpClientInstrumentation())
                // Sends everything to the address in OTEL_EXPORTER_OTLP_ENDPOINT.
                .UseOtlpExporter();
}

const string AUTH_CONNECTION_NAME = "AuthDatabase";
const string MISSING_CONNECTION_STRING =
        "The AuthDatabase connection string is missing.";

string connectionString = builder.Configuration
        .GetConnectionString(name: AUTH_CONNECTION_NAME)
        ?? throw new InvalidOperationException(
                message: MISSING_CONNECTION_STRING);

// DI: EF Core creates a scoped DbContext for each HTTP request.
builder.Services.AddDbContext<AuthDbContext>(
        optionsAction: options => options.UseSqlite(
                connectionString: connectionString));


// DIP: Application depends on the repository contract, not EF Core.
// Scoped lifetime shares the request's DbContext for consistent persistence.
builder.Services.AddScoped<IAuthSessionRepository, AuthSessionRepository>();


// Identity handles credential storage and password hashing.
// JWT authentication will be configured separately.
builder.Services.AddIdentityCore<AuthIdentityUser>()
        .AddEntityFrameworkStores<AuthDbContext>();

builder.Services.AddScoped<InitialAdminBootstrapper>();


// DIP: Identity verifies credentials without leaking into Application.
builder.Services.AddScoped<IAccountCredentialsVerifier, IdentityAccountCredentialsVerifier>();

// Read current account state when refreshing access tokens.
builder.Services.AddScoped<IUserAccountReader, IdentityUserAccountReader>();

// Administrative queries use a separate read contract.
builder.Services.AddScoped<IUserAccountListReader, IdentityUserAccountReader>();
builder.Services.AddScoped<AccountAdministrationAuthorizer>();
builder.Services.AddScoped<ListAccountsUseCase>();
builder.Services.AddScoped<GetAccountUseCase>();


// Share the request's DbContext across administrative operations.
builder.Services.AddScoped<IAccountAdministrationTransaction, AccountAdministrationTransaction>();
builder.Services.AddScoped<ILoginTransaction, AccountAdministrationTransaction>();

builder.Services.AddScoped<IUserAccountCreator, IdentityUserAccountCreator>();
builder.Services.AddScoped<CreateAccountUseCase>();


builder.Services.AddScoped<LastFullyAuthorizedAccountGuard>();

builder.Services.AddScoped<IUserAccountUpdater, IdentityUserAccountUpdater>();

builder.Services.AddScoped<IAccountSessionRevoker, AccountSessionRevoker>();

builder.Services.AddScoped<UpdateAccountUseCase>();
builder.Services.AddScoped<ChangeAccountPermissionUseCase>();

builder.Services.AddScoped<IUserAccountDeleter, IdentityUserAccountDeleter>();
builder.Services.AddScoped<DeleteAccountUseCase>();


builder.Services.AddScoped<IUserAccountPasswordResetter, IdentityUserAccountPasswordResetter>();
builder.Services.AddScoped<ResetAccountPasswordUseCase>();


// Each login request gets its own scoped use case.
// Scoped use cases share the request's persistence dependencies.
builder.Services.AddScoped<LoginUseCase>();
builder.Services.AddScoped<RefreshSessionUseCase>();
builder.Services.AddScoped<LogoutSessionUseCase>();


// Session lifetime rules shared across login requests.
builder.Services.AddSingleton(
        new LoginSessionSettings(
                IdleTimeout: TimeSpan.FromMinutes(30),
                AbsoluteTimeout: TimeSpan.FromHours(3)));


// Add services to the container.
const string JWT_SECTION = "Jwt";
const string JWT_ISSUER = "Issuer";
const string JWT_AUDIENCE = "Audience";
const string JWT_SIGNING_KEY = "SigningKey";

const string INVALID_JWT_CONFIGURATION =
        "JWT configuration is missing or invalid.";

const string INVALID_SIGNING_KEY =
        "JWT signing key must contain at least 32 bytes.";

const int MIN_SIGNING_KEY_BYTES = 32;

IConfigurationSection jwtConfiguration =
        builder.Configuration.GetRequiredSection(JWT_SECTION);

string? issuer = jwtConfiguration[JWT_ISSUER];
string? audience = jwtConfiguration[JWT_AUDIENCE];
string? signingKey = jwtConfiguration[JWT_SIGNING_KEY];

if (string.IsNullOrWhiteSpace(issuer)
        || string.IsNullOrWhiteSpace(audience)
        || string.IsNullOrWhiteSpace(signingKey))
{
        throw new InvalidOperationException(
                message: INVALID_JWT_CONFIGURATION);
}

// Decode the cryptographically generated key from secure configuration.
byte[] signingKeyBytes = Convert.FromBase64String(signingKey);

if (signingKeyBytes.Length < MIN_SIGNING_KEY_BYTES)
{
        throw new InvalidOperationException(
                message: INVALID_SIGNING_KEY);
}

// JWT Bearer validates incoming tokens before authorization policies run.
builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
                options.MapInboundClaims = false;

                options.TokenValidationParameters =
                        new TokenValidationParameters
                        {
                                ValidateIssuerSigningKey = true,
                                IssuerSigningKey =
                                        new SymmetricSecurityKey(signingKeyBytes),

                                ValidateIssuer = true,
                                ValidIssuer = issuer,

                                ValidateAudience = true,
                                ValidAudience = audience,

                                ValidateLifetime = true,
                                RequireExpirationTime = true,
                                RequireSignedTokens = true,
                                ClockSkew = TimeSpan.Zero
                        };
        });

builder.Services.AddAuthorization();


const string JWT_ACCESS_TOKEN_MINUTES = "AccessTokenMinutes";
const string INVALID_TOKEN_LIFETIME =
        "JWT access token lifetime must be positive.";

int accessTokenMinutes = jwtConfiguration.GetValue<int>(
        key: JWT_ACCESS_TOKEN_MINUTES);

if (accessTokenMinutes <= 0)
{
        throw new InvalidOperationException(
                message: INVALID_TOKEN_LIFETIME);
}

// TimeProvider makes token expiration deterministic in unit tests.
builder.Services.AddSingleton<TimeProvider>(
        implementationInstance: TimeProvider.System);

// DIP: The API resolves the interface, not the concrete JWT implementation.
builder.Services.AddSingleton<IAccessTokenIssuer>(
        implementationFactory: serviceProvider =>
                new JwtAccessTokenIssuer(
                        issuer: issuer,
                        audience: audience,
                        signingKeyBytes: signingKeyBytes,
                        accessTokenLifetime: TimeSpan.FromMinutes(
                                minutes: accessTokenMinutes),
                        timeProvider: serviceProvider.GetRequiredService<TimeProvider>()));


// DIP: Infrastructure provides secure refresh-token generation.
builder.Services.AddSingleton<IRefreshTokenService, RefreshTokenService>();


builder.Services.AddControllers();

// Centralized HTTP error handling.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DatabaseContentionExceptionHandler>();
builder.Services.AddOpenApi();

var app = builder.Build();


// ---------- Deployment configuration ----------

const string AUTO_MIGRATE_KEY = "Database:AutoMigrate";

const string BOOTSTRAP_ALLOW_KEY =
        "BootstrapAdmin:AllowNonDevelopment";

const string ADMIN_USERNAME_KEY = "BootstrapAdmin:Username";
const string ADMIN_PASSWORD_KEY = "BootstrapAdmin:Password";

const string BOOTSTRAP_NOT_ALLOWED =
        "Administrator bootstrap is not enabled for this environment.";

const string MISSING_CREDENTIALS =
        "Administrator bootstrap credentials are missing.";


// Security: Non-development bootstrap requires explicit permission.
// Normal API startup never creates an administrator.
if (bootstrapRequested
        && !app.Environment.IsDevelopment()
        && !app.Configuration.GetValue<bool>(key: BOOTSTRAP_ALLOW_KEY))
{
        throw new InvalidOperationException(
                message: BOOTSTRAP_NOT_ALLOWED);
}


// Apply pending migrations before accepting HTTP requests.
// Deployment uses a single AuthService instance with persistent SQLite storage.
if (app.Configuration.GetValue<bool>(key: AUTO_MIGRATE_KEY))
{
        using IServiceScope migrationScope =
                app.Services.CreateScope();

        AuthDbContext dbContext = migrationScope.ServiceProvider
                .GetRequiredService<AuthDbContext>();

        await dbContext.Database.MigrateAsync();
}


// ---------- Initial administrator bootstrap ----------

if (bootstrapRequested)
{
        string? username = app.Configuration[ADMIN_USERNAME_KEY];
        string? password = app.Configuration[ADMIN_PASSWORD_KEY];

        // Fail early instead of creating an account with invalid credentials.
        if (string.IsNullOrWhiteSpace(username)
                || string.IsNullOrWhiteSpace(password))
        {
                throw new InvalidOperationException(
                        message: MISSING_CREDENTIALS);
        }

        // A DI scope keeps UserManager and DbContext scoped together.
        using IServiceScope scope = app.Services.CreateScope();

        InitialAdminBootstrapper bootstrapper =
                scope.ServiceProvider
                        .GetRequiredService<InitialAdminBootstrapper>();

        await bootstrapper.RunAsync(
                username: username,
                password: password);

        Console.WriteLine("Initial administrator created successfully.");

        // Exit before the HTTP server starts.
        return;
}


// ---------- HTTP request pipeline ----------

if (app.Environment.IsDevelopment())
{
        app.MapOpenApi();
}

app.UseExceptionHandler();


// Nginx Proxy Manager terminates public HTTPS.
const string TLS_PROXY_KEY = "Deployment:BehindTlsProxy";

if (!app.Configuration.GetValue<bool>(key: TLS_PROXY_KEY))
{
        app.UseHttpsRedirection();
}


// Serve the Blazor frontend from the same origin as the API.
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();


// Authentication identifies the caller before authorization checks permissions.
app.UseAuthentication();

app.UseAuthorization();


// Verify database connectivity without exposing data.
app.MapGet(
        pattern: "/health",
        handler: async (
                AuthDbContext dbContext,
                CancellationToken cancellationToken) =>
        {
                bool reachable = await dbContext.Database.CanConnectAsync(
                        cancellationToken: cancellationToken);

                return Results.StatusCode(
                        statusCode: reachable
                                ? StatusCodes.Status200OK
                                : StatusCodes.Status503ServiceUnavailable);
        })
        .AllowAnonymous();


app.MapControllers();

// Unknown API routes must not return the Blazor HTML page.
app.MapFallback(
        pattern: "/api/{**path}",
        handler: () => Results.NotFound());

// Support client-side navigation in Blazor.
app.MapFallbackToFile(filePath: "index.html");

app.Run();
