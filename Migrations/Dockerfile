# The migrator image (api-migrations), run by the caj-learning-migrate-<env>-<region> Container Apps job. Build with
# the repo root as context, like Api/Dockerfile.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Directory.Build.props", "Directory.Packages.props", "./"]
COPY ["Migrations/Migrations.csproj", "Migrations/"]
RUN dotnet restore "./Migrations/Migrations.csproj"
COPY . .
WORKDIR "/src/Migrations"
RUN dotnet publish "./Migrations.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
USER $APP_UID
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Migrations.dll"]
