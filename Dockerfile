# syntax=docker/dockerfile:1
# One image serves the API and the built SPA (same origin). It is the only production build path:
# azd and CI both build this file; the Aspire AppHost is local development only.

# ── 1. Frontend ────────────────────────────────────────────────────────────────────────────────────────────────
FROM node:22-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# ── 2. Backend ─────────────────────────────────────────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Build settings first, so the restore layer is cached until a project file changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Mottainai.ServiceDefaults/Mottainai.ServiceDefaults.csproj src/Mottainai.ServiceDefaults/
COPY src/Mottainai.Web/Mottainai.Web.csproj src/Mottainai.Web/
RUN dotnet restore src/Mottainai.Web/Mottainai.Web.csproj
COPY src/Mottainai.ServiceDefaults/ src/Mottainai.ServiceDefaults/
COPY src/Mottainai.Web/ src/Mottainai.Web/
# The built SPA goes into wwwroot so that it is part of the publish output.
COPY --from=web /web/dist/ src/Mottainai.Web/wwwroot/
RUN dotnet publish src/Mottainai.Web/Mottainai.Web.csproj -c Release --no-restore -o /app /p:UseAppHost=false

# ── 3. Runtime ─────────────────────────────────────────────────────────────────────────────────────────────────
# Chiseled image: no shell, no package manager, non-root user (UID 1654) and port 8080 by default.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS final
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "Mottainai.Web.dll"]
