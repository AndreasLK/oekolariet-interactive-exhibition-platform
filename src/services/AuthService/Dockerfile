# ---------- Stage 1: build ----------
# Use the SDK image to restore, compile and publish AuthService.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build

WORKDIR /src

# Copy project files first to benefit from Docker layer caching.
COPY ["src/services/AuthService/AuthService.API/AuthService.API.csproj", "src/services/AuthService/AuthService.API/"]
COPY ["src/services/AuthService/AuthService.Application/AuthService.Application.csproj", "src/services/AuthService/AuthService.Application/"]
COPY ["src/services/AuthService/AuthService.Domain/AuthService.Domain.csproj", "src/services/AuthService/AuthService.Domain/"]
COPY ["src/services/AuthService/AuthService.Infrastructure/AuthService.Infrastructure.csproj", "src/services/AuthService/AuthService.Infrastructure/"]
COPY ["src/services/AuthService/AuthService.Sdk/AuthService.Sdk.csproj", "src/services/AuthService/AuthService.Sdk/"]
COPY ["src/services/AuthService/AuthService.Components/AuthService.Components.csproj", "src/services/AuthService/AuthService.Components/"]
COPY ["src/services/AuthService/AuthService.Presentation/AuthService.Presentation.csproj", "src/services/AuthService/AuthService.Presentation/"]
COPY ["src/Aspire/OekolarietServiceDefaults/", "src/Aspire/OekolarietServiceDefaults/"]

RUN dotnet restore "src/services/AuthService/AuthService.API/AuthService.API.csproj"

# Copy source code and publish the application.
COPY ["src/services/AuthService/", "src/services/AuthService/"]

RUN dotnet publish "src/services/AuthService/AuthService.API/AuthService.API.csproj" --configuration Release --no-restore --output /app/publish


# ---------- Stage 2: runtime ----------
# The runtime image does not contain the compiler or SDK.
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime

WORKDIR /app

# Install curl for container health checks.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

# Prepare a writable directory for the persistent SQLite database.
RUN mkdir -p /app/data \
    && chown app:app /app/data

COPY --from=build /app/publish .

# Security: Run the application as a non-root user.
USER app

# Nginx Proxy Manager terminates HTTPS outside the container.
ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "AuthService.API.dll"]