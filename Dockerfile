# syntax=docker/dockerfile:1
# Container image of the ASP.NET Core API (used by Render). The React site is not included yet:
# it is published with -p:IncludeFrontend=false. Build context: the repository root.

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from the project files only, so this layer is cached until dependencies change.
COPY src/backend/Portfolio.Domain/Portfolio.Domain.csproj src/backend/Portfolio.Domain/
COPY src/backend/Portfolio.Application/Portfolio.Application.csproj src/backend/Portfolio.Application/
COPY src/backend/Portfolio.Infrastructure/Portfolio.Infrastructure.csproj src/backend/Portfolio.Infrastructure/
COPY src/backend/Portfolio.Api/Portfolio.Api.csproj src/backend/Portfolio.Api/
RUN dotnet restore src/backend/Portfolio.Api/Portfolio.Api.csproj

COPY src/backend/ src/backend/
RUN dotnet publish src/backend/Portfolio.Api/Portfolio.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app \
    -p:IncludeFrontend=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Render routes traffic to port 10000 by default (PORT). Production settings and secrets come from
# the service's environment variables (see render.yaml and Docs/DEPLOY.md), never from the image.
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=10000 \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 10000

# Non-root user provided by the official .NET images.
USER $APP_UID
ENTRYPOINT ["dotnet", "Portfolio.Api.dll"]
