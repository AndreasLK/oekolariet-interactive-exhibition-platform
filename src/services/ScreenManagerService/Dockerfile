FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY ["src/services/ContentService/ContentService.Sdk/ContentService.Sdk.csproj", "src/services/ContentService/ContentService.Sdk/"]
COPY ["src/services/ScreenManagerService/ScreenManagerService.Domain/ScreenManagerService.Domain.csproj", "src/services/ScreenManagerService/ScreenManagerService.Domain/"]
COPY ["src/services/ScreenManagerService/ScreenManagerService.Facade/ScreenManagerService.Facade.csproj", "src/services/ScreenManagerService/ScreenManagerService.Facade/"]
COPY ["src/services/ScreenManagerService/ScreenManagerService.Sdk/ScreenManagerService.Sdk.csproj", "src/services/ScreenManagerService/ScreenManagerService.Sdk/"]
COPY ["src/services/ScreenManagerService/ScreenManagerService.Application/ScreenManagerService.Application.csproj", "src/services/ScreenManagerService/ScreenManagerService.Application/"]
COPY ["src/services/ScreenManagerService/ScreenManagerService.Infrastructure/ScreenManagerService.Infrastructure.csproj", "src/services/ScreenManagerService/ScreenManagerService.Infrastructure/"]
COPY ["src/services/ScreenManagerService/ScreenManagerService.Api/ScreenManagerService.Api.csproj", "src/services/ScreenManagerService/ScreenManagerService.Api/"]
COPY ["src/Aspire/OekolarietServiceDefaults/", "src/Aspire/OekolarietServiceDefaults/"]

RUN dotnet restore "src/services/ScreenManagerService/ScreenManagerService.Api/ScreenManagerService.Api.csproj"

COPY ["src/services/ContentService/ContentService.Sdk/", "src/services/ContentService/ContentService.Sdk/"]
COPY ["src/services/ScreenManagerService/", "src/services/ScreenManagerService/"]
RUN dotnet publish "src/services/ScreenManagerService/ScreenManagerService.Api/ScreenManagerService.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

USER app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=15s --retries=3 \
        CMD curl --fail --silent http://localhost:8080/api/v1/health || exit 1

ENTRYPOINT ["dotnet", "ScreenManagerService.Api.dll"]

