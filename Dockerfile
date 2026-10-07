# syntax=docker/dockerfile:1.7
#
# ATMACA Ground Station: one build for the two images of docker-compose.yml (build context: repository root).
#   target "app"       Blazor Server application, with INAV's blackbox_decode as a separate program (NFR-L6)
#   target "migrator"  database migrations and seed data; runs once before the app starts
# Deployment notes: docs/deployment.md

ARG DOTNET_VERSION=10.0

# ---------------------------------------------------------------------------------------------------------------------
# blackbox_decode from INAV blackbox-tools (GPL-3.0), built unmodified from the release source. Ubuntu 24.04 like the
# .NET runtime image, so the binary finds the same C library. Version and SHA-256 of the archive are updated together.
# 9.0.0 is the latest release (there is no 9.1 release); that it decodes the logs of INAV 9.1.0 without errors is
# checked with the first bench log (docs/inav-notes.md, open items).
# ---------------------------------------------------------------------------------------------------------------------
FROM ubuntu:24.04 AS decoder
RUN apt-get update \
    && apt-get install -y --no-install-recommends gcc libc6-dev make \
    && rm -rf /var/lib/apt/lists/*
ADD --checksum=sha256:1ab5900e9495d7d6707e870139f89997f38f4240a548db44b781a7ef422253bd \
    https://github.com/iNavFlight/blackbox-tools/archive/refs/tags/v9.0.0.tar.gz /tmp/blackbox-tools.tar.gz
RUN mkdir /blackbox-tools \
    && tar -xzf /tmp/blackbox-tools.tar.gz -C /blackbox-tools --strip-components=1 \
    && make -C /blackbox-tools obj/blackbox_decode \
    && /blackbox-tools/obj/blackbox_decode --version

# ---------------------------------------------------------------------------------------------------------------------
# Build: client libraries (wwwroot/libs is not in Git: "abp install-libs" needs Node.js and yarn) and publish.
# ---------------------------------------------------------------------------------------------------------------------
# Node 24: required by the client libraries of ABP (e.g. select2 4.1 declares engines.node >= 24)
FROM node:24-bookworm-slim AS node

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
# The complete Node.js distribution of the node image (node, npm, npx, corepack) and its yarn 1 in /opt; install-libs
# calls npx and yarn. Symbolic links are copied as links.
COPY --from=node /usr/local/bin/ /usr/local/bin/
COPY --from=node /usr/local/lib/node_modules/ /usr/local/lib/node_modules/
COPY --from=node /opt/ /opt/
RUN node --version && npm --version && npx --version && yarn --version
ARG ABP_CLI_VERSION=3.0.6
RUN dotnet tool install --global Volo.Abp.Studio.Cli --version ${ABP_CLI_VERSION}
ENV PATH="${PATH}:/root/.dotnet/tools"
# The first start of the CLI downloads its extensions and then restarts itself in a new process, whose work is lost
# when the build step ends. So it is started once here, and install-libs below runs with the extensions in place.
RUN abp help > /dev/null 2>&1 || true

WORKDIR /src
COPY . .
# Without wwwroot/libs ABP answers every request with an error page, so the build fails when a library is missing
# (one of ABP's own and the two of the flight analysis page).
RUN --mount=type=cache,id=atmaca-yarn,target=/usr/local/share/.cache/yarn \
    cd src/Atmaca.GroundStation.Blazor \
    && abp install-libs \
    && test -f wwwroot/libs/abp/core/abp.js \
    && test -f wwwroot/libs/leaflet/leaflet.js \
    && test -f wwwroot/libs/uplot/uPlot.iife.min.js
RUN --mount=type=cache,id=atmaca-nuget,target=/root/.nuget/packages \
    dotnet publish src/Atmaca.GroundStation.Blazor -c Release -o /out/app \
    && dotnet publish src/Atmaca.GroundStation.DbMigrator -c Release -o /out/migrator \
    && test -f /out/app/wwwroot/libs/leaflet/leaflet.js

# ---------------------------------------------------------------------------------------------------------------------
# Database migrator (one-shot service "migrator")
# ---------------------------------------------------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS migrator
WORKDIR /app
COPY --from=build /out/migrator .
RUN mkdir -p /app/Logs && chown "$APP_UID:$APP_UID" /app/Logs
USER $APP_UID
ENTRYPOINT ["dotnet", "Atmaca.GroundStation.DbMigrator.dll"]

# ---------------------------------------------------------------------------------------------------------------------
# Application (service "app"), listens on 8080 behind the reverse proxy
# ---------------------------------------------------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS app
COPY --from=decoder /blackbox-tools/obj/blackbox_decode /usr/local/bin/blackbox_decode
COPY --from=decoder /blackbox-tools/LICENSE /usr/share/doc/blackbox-tools/LICENSE
WORKDIR /app
COPY --from=build /out/app .
# Data volume (original logs, keys) and log files, writable by the non-root user of the image
RUN mkdir -p /var/lib/atmaca /app/Logs && chown "$APP_UID:$APP_UID" /var/lib/atmaca /app/Logs
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Atmaca.GroundStation.Blazor.dll"]
