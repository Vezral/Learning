# Routine local commands (README.md, "Running the app locally"). `just` alone lists them, by group.
# Each recipe is named and grouped after what it acts on (.claude/rules/justfile.md).

# Git Bash's sh is often not on PATH in a PowerShell terminal; the recipes run in either shell.
set windows-shell := ["powershell.exe", "-NoLogo", "-NoProfile", "-Command"]

# .env holds the local sa password (README.md, "Configuring .env").
set dotenv-load

# The local stack's database (compose.yaml), from the host.
local-database := "Server=localhost,1433;Database=Learning;User Id=sa;Password=" + env("MSSQL_SA_PASSWORD", "") + ";TrustServerCertificate=True"

[private]
default:
    @just --list

# Start SQL Server, Azurite, the Service Bus emulator, the migrations, then the API on http://localhost:9000
[group('docker')]
docker-up:
    docker compose up -d --build

# Follow a service's logs
[group('docker')]
docker-logs service="api":
    docker compose logs -f {{ service }}

# Stop the stack; keeps the database
[group('docker')]
docker-down:
    docker compose down

# Delete the local database and start again
[group('docker')]
docker-reset-db:
    docker compose down -v
    docker compose up -d --build

# Export the local database's rows to src/Migrations/DevData (the stack must be running)
[group('db')]
db-export-dev-data $ConnectionStrings__Database=local-database:
    dotnet run --project src/Migrations -- --ExportDevData src/Migrations/DevData

# Run the heartbeat function with Core Tools against the local database (the stack must be running)
[group('heartbeat')]
[working-directory('src/Functions/Heartbeat')]
heartbeat-start $ConnectionStrings__Database=local-database:
    func start
