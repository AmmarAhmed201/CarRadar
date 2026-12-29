# syntax=docker/dockerfile:1
# Two images from one build: `--target api` (the HTTP API, Hangfire and the scrapers) and
# `--target migrator` (applies migrations and seed data, then exits). docker-compose.yml builds both.

ARG DOTNET_VERSION=10.0

# ---------- shared restore ----------
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS restore
WORKDIR /src
COPY common.props NuGet.Config CarRadar.slnx ./
COPY src/ src/
RUN dotnet restore src/CarRadar.HttpApi.Host/CarRadar.HttpApi.Host.csproj \
 && dotnet restore src/CarRadar.DbMigrator/CarRadar.DbMigrator.csproj

# ---------- API build ----------
FROM restore AS api-build
# The login pages (MVC) need their client libraries; `abp install-libs` copies them into wwwroot/libs.
RUN apt-get update \
 && apt-get install -y --no-install-recommends nodejs npm \
 && npm install -g yarn@1.22.22 \
 && rm -rf /var/lib/apt/lists/*
RUN dotnet tool install --global Volo.Abp.Studio.Cli --version 3.1.5
ENV PATH="${PATH}:/root/.dotnet/tools"
RUN cd src/CarRadar.HttpApi.Host && abp install-libs
RUN dotnet publish src/CarRadar.HttpApi.Host/CarRadar.HttpApi.Host.csproj -c Release -o /app --no-restore

# OpenIddict signs tokens with this certificate. It is made at build time with the passphrase the API is
# given at run time (AuthServer__CertificatePassPhrase); a rebuild makes a new one, which only means
# signing in again.
ARG OPENIDDICT_CERT_PASSPHRASE
RUN test -n "$OPENIDDICT_CERT_PASSPHRASE" || (echo "OPENIDDICT_CERT_PASSPHRASE build arg is required" && exit 1)
RUN dotnet dev-certs https -v -ep /app/openiddict.pfx -p "$OPENIDDICT_CERT_PASSPHRASE" \
 && chmod 644 /app/openiddict.pfx

# ---------- migrator build ----------
FROM restore AS migrator-build
RUN dotnet publish src/CarRadar.DbMigrator/CarRadar.DbMigrator.csproj -c Release -o /app --no-restore

# ---------- API image ----------
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS api
WORKDIR /app
COPY --from=api-build /app .

# Headless Chromium for the sites that refuse plain HTTP clients (Hatla2ee, ContactCars, Dubizzle).
# Installed with the Playwright driver that ships inside the app, so its version always matches the
# Microsoft.Playwright package. --with-deps pulls the system libraries Chromium needs.
ENV PLAYWRIGHT_BROWSERS_PATH=/ms-playwright
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && ./.playwright/node/linux-x64/node ./.playwright/package/cli.js install --with-deps chromium \
 && rm -rf /var/lib/apt/lists/* \
 && mkdir -p /app/Logs /data-protection \
 && chown -R "$APP_UID" /app/Logs /data-protection /ms-playwright

USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DataProtection__KeysPath=/data-protection
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=10s --start-period=60s --retries=3 \
  CMD curl -fsS http://localhost:8080/health-status || exit 1
ENTRYPOINT ["dotnet", "CarRadar.HttpApi.Host.dll"]

# ---------- migrator image ----------
# ABP modules pull in the ASP.NET Core shared framework, so the plain runtime image is not enough.
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS migrator
WORKDIR /app
COPY --from=migrator-build /app .
RUN mkdir -p /app/Logs && chown "$APP_UID" /app/Logs
USER $APP_UID
ENTRYPOINT ["dotnet", "CarRadar.DbMigrator.dll"]
