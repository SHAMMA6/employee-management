# syntax=docker/dockerfile:1
# API image (PLAN §11.4). Build context: the repository root, because the demo seed file lives in database/seed-data.
#   docker build -f backend/EmployeeManagement.Api/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Restore first (cached until a project file or package version changes). global.json is not used here: it pins an
# exact SDK feature band for local and CI builds, while this image already pins the SDK line (9.0).
COPY .editorconfig ./
COPY backend/Directory.Build.props backend/Directory.Packages.props backend/
COPY backend/EmployeeManagement.Domain/EmployeeManagement.Domain.csproj backend/EmployeeManagement.Domain/
COPY backend/EmployeeManagement.Application/EmployeeManagement.Application.csproj backend/EmployeeManagement.Application/
COPY backend/EmployeeManagement.Infrastructure/EmployeeManagement.Infrastructure.csproj backend/EmployeeManagement.Infrastructure/
COPY backend/EmployeeManagement.Api/EmployeeManagement.Api.csproj backend/EmployeeManagement.Api/
RUN dotnet restore backend/EmployeeManagement.Api/EmployeeManagement.Api.csproj

COPY backend/ backend/
COPY database/seed-data/ database/seed-data/
RUN rm -f backend/global.json
RUN dotnet publish backend/EmployeeManagement.Api/EmployeeManagement.Api.csproj \
    --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

# Runtime: Debian-based ASP.NET image (includes tzdata and ICU, so the Asia/Dubai IANA zone resolves).
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

# Signatures are stored outside the web root on a volume; the non-root app user must own the folder (D-10, S8).
RUN mkdir -p /app/App_Data/signatures && chown -R "$APP_UID" /app/App_Data

COPY --from=build /app/publish .

# Fail the build early if the business time zone is missing from the image.
RUN test -f /usr/share/zoneinfo/Asia/Dubai

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "EmployeeManagement.Api.dll"]
