# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore first, with only the project files, so this layer is cached until a package changes.
COPY IncidentTracker.Domain/*.csproj IncidentTracker.Domain/
COPY IncidentTracker.Application/*.csproj IncidentTracker.Application/
COPY IncidentTracker.Infrastructure/*.csproj IncidentTracker.Infrastructure/
COPY IncidentTracker.Web/*.csproj IncidentTracker.Web/
RUN dotnet restore IncidentTracker.Web/IncidentTracker.Web.csproj

COPY IncidentTracker.Domain/ IncidentTracker.Domain/
COPY IncidentTracker.Application/ IncidentTracker.Application/
COPY IncidentTracker.Infrastructure/ IncidentTracker.Infrastructure/
COPY IncidentTracker.Web/ IncidentTracker.Web/
RUN dotnet publish IncidentTracker.Web/IncidentTracker.Web.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app .
# Where compose mounts the cookie keys and, with Storage__Provider=Folder, the attachments; a new volume copies this ownership.
RUN mkdir /keys /files && chown app:app /keys /files

# The aspnet image runs as the unprivileged "app" user from .NET 8; plain HTTP behind a reverse proxy / the compose network.
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "IncidentTracker.Web.dll"]
