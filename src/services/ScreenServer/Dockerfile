FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY ["src/services/ContentService/ContentService.Sdk/ContentService.Sdk.csproj", "src/services/ContentService/ContentService.Sdk/"]
COPY ["src/services/HighscoreService/HighscoreService.Sdk/HighscoreService.Sdk.csproj", "src/services/HighscoreService/HighscoreService.Sdk/"]
COPY ["src/services/ScreenManagerService/ScreenManagerService.Sdk/ScreenManagerService.Sdk.csproj", "src/services/ScreenManagerService/ScreenManagerService.Sdk/"]
COPY ["src/services/ScreenServer/ScreenServer.Domain/ScreenServer.Domain.csproj", "src/services/ScreenServer/ScreenServer.Domain/"]
COPY ["src/services/ScreenServer/ScreenServer.Facade/ScreenServer.Facade.csproj", "src/services/ScreenServer/ScreenServer.Facade/"]
COPY ["src/services/ScreenServer/ScreenServer.Application/ScreenServer.Application.csproj", "src/services/ScreenServer/ScreenServer.Application/"]
COPY ["src/services/ScreenServer/ScreenServer.Infrastructure/ScreenServer.Infrastructure.csproj", "src/services/ScreenServer/ScreenServer.Infrastructure/"]
COPY ["src/services/ScreenServer/ScreenServer.Kiosk/ScreenServer.Kiosk.csproj", "src/services/ScreenServer/ScreenServer.Kiosk/"]
COPY ["src/services/ScreenServer/ScreenServer.Api/ScreenServer.Api.csproj", "src/services/ScreenServer/ScreenServer.Api/"]
COPY ["src/Aspire/OekolarietServiceDefaults/", "src/Aspire/OekolarietServiceDefaults/"]

RUN dotnet restore "src/services/ScreenServer/ScreenServer.Api/ScreenServer.Api.csproj"

COPY ["src/services/ContentService/ContentService.Sdk/", "src/services/ContentService/ContentService.Sdk/"]
COPY ["src/services/HighscoreService/HighscoreService.Sdk/", "src/services/HighscoreService/HighscoreService.Sdk/"]
COPY ["src/services/ScreenManagerService/ScreenManagerService.Sdk/", "src/services/ScreenManagerService/ScreenManagerService.Sdk/"]
COPY ["src/services/ScreenServer/", "src/services/ScreenServer/"]

RUN dotnet publish "src/services/ScreenServer/ScreenServer.Api/ScreenServer.Api.csproj" --no-restore -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /app/data && chown -R app:app /app/data

COPY --from=build /app/publish .

USER app
ENV ASPNETCORE_URLS=http://+:8080
ENV ScreenServer__DataDirectory=/app/data
EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=15s --retries=3 \
        CMD curl --fail --silent http://localhost:8080/api/v1/health || exit 1

ENTRYPOINT ["dotnet", "ScreenServer.Api.dll"]
