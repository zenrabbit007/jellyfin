# Generic Jellyfin fork image: builds the Jellyfin server from this repository
# (zenrabbit007/jellyfin) and the Jellyfin web client from the
# zenrabbit007/jellyfin-web fork, packaged on the LinuxServer Jellyfin base
# image (keeps bundled ffmpeg, fonts and init).
#
# Build from the jellyfin-server repository root:
#   docker build -t jellyfin:fork .
#
# Web fork overrides:
#   --build-arg JELLYFIN_WEB_REPO=https://github.com/zenrabbit007/jellyfin-web.git
#   --build-arg JELLYFIN_WEB_REF=master
#
# If the web fork is private, pass a URL with credentials or a PAT, e.g.
#   --build-arg JELLYFIN_WEB_REPO=https://<token>@github.com/zenrabbit007/jellyfin-web.git
#
# Toolchain overrides:
#   --build-arg DOTNET_SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:11.0
#   --build-arg NODE_IMAGE=node:24-bookworm

ARG JELLYFIN_WEB_REPO=https://github.com/zenrabbit007/jellyfin-web.git
ARG JELLYFIN_WEB_REF=master
ARG DOTNET_SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:11.0
ARG NODE_IMAGE=node:24-bookworm

FROM ${NODE_IMAGE} AS jellyfin-web
ARG JELLYFIN_WEB_REPO
ARG JELLYFIN_WEB_REF
RUN apt-get update && apt-get install -y --no-install-recommends git ca-certificates && rm -rf /var/lib/apt/lists/*
WORKDIR /src
RUN git init -q . && git remote add origin "${JELLYFIN_WEB_REPO}" && git fetch --depth 1 origin "${JELLYFIN_WEB_REF}" && git checkout -q FETCH_HEAD
RUN npm ci --no-audit --no-fund && npm run build:production

FROM ${DOTNET_SDK_IMAGE} AS jellyfin-server
WORKDIR /src
COPY . .
RUN dotnet publish Jellyfin.Server/Jellyfin.Server.csproj --configuration Release --output /server --self-contained --runtime linux-x64 -p:DebugSymbols=false -p:DebugType=none

FROM lscr.io/linuxserver/jellyfin:latest
RUN rm -rf /usr/lib/jellyfin/bin && mkdir -p /usr/lib/jellyfin/bin
COPY --from=jellyfin-server /server/ /usr/lib/jellyfin/bin/
RUN rm -rf /usr/share/jellyfin/web
COPY --from=jellyfin-web /src/dist/ /usr/share/jellyfin/web/
