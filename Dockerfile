# Stage 1: build. The SDK image is large and never ships.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy only the project files first: this layer (and the restore) stays cached
# until a package reference changes, not on every source edit.
COPY Directory.Build.props ./
COPY src/Warehouse.Domain/Warehouse.Domain.csproj src/Warehouse.Domain/
COPY src/Warehouse.Application/Warehouse.Application.csproj src/Warehouse.Application/
COPY src/Warehouse.Infrastructure/Warehouse.Infrastructure.csproj src/Warehouse.Infrastructure/
COPY src/Warehouse.Api/Warehouse.Api.csproj src/Warehouse.Api/
RUN dotnet restore src/Warehouse.Api/Warehouse.Api.csproj

COPY src/ src/
RUN dotnet publish src/Warehouse.Api/Warehouse.Api.csproj -c Release -o /app --no-restore

# Stage 2: runtime. Only the ASP.NET runtime plus the published output.
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# curl is only for the compose healthcheck; the aspnet image does not include it.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app ./

# Run as the non-root user that the .NET 8 images provide.
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Warehouse.Api.dll"]
