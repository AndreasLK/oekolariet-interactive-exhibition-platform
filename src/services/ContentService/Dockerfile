FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore dependencies using project files first for Docker layer caching.
COPY src/services/ContentService/ContentService.Domain/ContentService.Domain.csproj src/services/ContentService/ContentService.Domain/
COPY src/services/ContentService/ContentService.Application/ContentService.Application.csproj src/services/ContentService/ContentService.Application/
COPY src/services/ContentService/ContentService.Facade/ContentService.Facade.csproj src/services/ContentService/ContentService.Facade/
COPY src/services/ContentService/ContentService.Infrastructure/ContentService.Infrastructure.csproj src/services/ContentService/ContentService.Infrastructure/
COPY src/services/ContentService/ContentService.Sdk/ContentService.Sdk.csproj src/services/ContentService/ContentService.Sdk/
COPY src/services/ContentService/ContentService.Api/ContentService.Api.csproj src/services/ContentService/ContentService.Api/
COPY ["src/Aspire/OekolarietServiceDefaults/", "src/Aspire/OekolarietServiceDefaults/"]

RUN dotnet restore src/services/ContentService/ContentService.Api/ContentService.Api.csproj

# Copy source and publish the Release API artifact.
COPY src/services/ContentService/ src/services/ContentService/
RUN dotnet publish src/services/ContentService/ContentService.Api/ContentService.Api.csproj --no-restore --configuration Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

# Run as non-root user provided by the official .NET 11 ASP.NET runtime image.
USER $APP_UID
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

ENTRYPOINT ["dotnet", "ContentService.Api.dll"]
