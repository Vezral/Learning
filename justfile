# Routine local commands (README.md, "Running the app locally"). `just` alone lists them.

# Git Bash's sh is often not on PATH in a PowerShell terminal; the recipes run in either shell.
set windows-shell := ["powershell.exe", "-NoLogo", "-NoProfile", "-Command"]

[private]
default:
    @just --list

# Start SQL Server, the migrations, then the API on http://localhost:9000
docker-up:
    docker compose up -d --build

# Stop the stack; keeps the database
docker-down:
    docker compose down

# Delete the local database and start again
docker-reset-db:
    docker compose down -v
    docker compose up -d --build

# Follow a service's logs
docker-logs service="api":
    docker compose logs -f {{ service }}
