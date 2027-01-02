# ---------- Stage 1: build ----------
# The SDK image has the compiler. It is only used to build and is not part of the final image.
# The build context is the root of the repository, because EditorService uses
# shared SDKs and authentication libraries outside the EditorService folder.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Copy only the project files first and restore.
# Docker caches this layer, so packages are only downloaded again when a .csproj changes.
COPY ["src/services/EditorService/EditorService.Api/EditorService.Api.csproj", "src/services/EditorService/EditorService.Api/"]
COPY ["src/services/EditorService/EditorService.Application/EditorService.Application.csproj", "src/services/EditorService/EditorService.Application/"]
COPY ["src/services/EditorService/EditorService.Domain/EditorService.Domain.csproj", "src/services/EditorService/EditorService.Domain/"]
COPY ["src/services/EditorService/EditorService.Facade/EditorService.Facade.csproj", "src/services/EditorService/EditorService.Facade/"]
COPY ["src/services/EditorService/EditorService.Infrastructure/EditorService.Infrastructure.csproj", "src/services/EditorService/EditorService.Infrastructure/"]
COPY ["src/services/EditorService/EditorService.Presentation/EditorService.Presentation.csproj", "src/services/EditorService/EditorService.Presentation/"]
COPY ["src/services/EditorService/EditorService.Sdk/EditorService.Sdk.csproj", "src/services/EditorService/EditorService.Sdk/"]
COPY ["src/services/ContentService/ContentService.Components/ContentService.Components.csproj", "src/services/ContentService/ContentService.Components/"]
COPY ["src/services/ContentService/ContentService.Sdk/ContentService.Sdk.csproj", "src/services/ContentService/ContentService.Sdk/"]
COPY ["src/services/ScreenManagerService/ScreenManagerService.Sdk/ScreenManagerService.Sdk.csproj", "src/services/ScreenManagerService/ScreenManagerService.Sdk/"]
COPY ["src/services/HighscoreService/HighscoreService.Sdk/HighscoreService.Sdk.csproj", "src/services/HighscoreService/HighscoreService.Sdk/"]


# Include shared authentication project dependencies.
COPY ["src/services/AuthService/AuthService.Sdk/AuthService.Sdk.csproj", "src/services/AuthService/AuthService.Sdk/"]
COPY ["src/services/AuthService/AuthService.Components/AuthService.Components.csproj", "src/services/AuthService/AuthService.Components/"]
COPY ["src/services/AuthService/AuthService.AspNetCore/AuthService.AspNetCore.csproj", "src/services/AuthService/AuthService.AspNetCore/"]
COPY ["src/Aspire/OekolarietServiceDefaults/", "src/Aspire/OekolarietServiceDefaults/"]

RUN dotnet restore "src/services/EditorService/EditorService.Api/EditorService.Api.csproj"

# Copy the source code the Api needs, and publish a Release build.
COPY ["src/services/EditorService/", "src/services/EditorService/"]
COPY ["src/services/ContentService/ContentService.Components/", "src/services/ContentService/ContentService.Components/"]
COPY ["src/services/ContentService/ContentService.Sdk/", "src/services/ContentService/ContentService.Sdk/"]
COPY ["src/services/ScreenManagerService/ScreenManagerService.Sdk/", "src/services/ScreenManagerService/ScreenManagerService.Sdk/"]
COPY ["src/services/HighscoreService/HighscoreService.Sdk/", "src/services/HighscoreService/HighscoreService.Sdk/"]

# Include only the shared authentication libraries.
COPY ["src/services/AuthService/AuthService.Sdk/", "src/services/AuthService/AuthService.Sdk/"]
COPY ["src/services/AuthService/AuthService.Components/", "src/services/AuthService/AuthService.Components/"]
COPY ["src/services/AuthService/AuthService.AspNetCore/", "src/services/AuthService/AuthService.AspNetCore/"]

RUN dotnet publish "src/services/EditorService/EditorService.Api/EditorService.Api.csproj" --configuration Release --no-restore --output /app/publish

# ---------- Stage 2: runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app

# curl is needed by the health check. Installed as root, before switching user.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

# Run as the built-in non-root user, so the container has fewer rights (security).
USER app

COPY --from=build /app/publish .

# .NET listens on port 8080 inside the container by default.
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

# Docker calls /health every 30 seconds. After 3 failures the container is marked "unhealthy".
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
    CMD curl --fail http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "EditorService.Api.dll"]