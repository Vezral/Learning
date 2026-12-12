# Learning

Practice repository for infrastructure as code for a multi-region web app on Azure: an ASP.NET Core API, the
Terraform for its Azure resources, and the Azure Pipelines that deploy it to dev and prod.

## Prerequisites

To run the app locally:

| Tool | Used for |
| --- | --- |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | SQL Server, Azurite, the Service Bus emulator, migrations and the API in Docker Compose; the integration tests |
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | Building, testing, `dotnet format`, running outside the containers |
| [VS Code](https://code.visualstudio.com/) with the recommended extensions (`.vscode/extensions.json`) | Editing, debugging, `src/Api/Api.http` |
| [Git](https://git-scm.com/) (on Windows, with Git Bash) | Cloning; the shell commands in the READMEs |
| [just](https://just.systems/) (optional) | Shortcuts for the local stack (`justfile`) |
| [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local) v4 | Running and debugging the heartbeat function (`func`) |

To set up Azure (see [infra/README.md](infra/README.md)), also:

| Tool or account | Used for |
| --- | --- |
| [Azure subscription](https://azure.microsoft.com/free/) | Everything the Terraform creates |
| [Azure DevOps organisation](https://dev.azure.com/) | Pipelines, environments, approvals |
| [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) | Signing in, the manual setup steps |
| [Terraform](https://developer.hashicorp.com/terraform/install) 1.9 or later | Applying `infra/bootstrap` locally |
| [go-sqlcmd](https://learn.microsoft.com/sql/tools/sqlcmd/go-sqlcmd-utility) (optional) | Break-glass access to the Azure SQL databases |

On Windows, the tools install with winget:

```powershell
winget install Docker.DockerDesktop Microsoft.DotNet.SDK.10 Microsoft.VisualStudioCode Git.Git Casey.Just
winget install Microsoft.Azure.FunctionsCoreTools
winget install Microsoft.AzureCLI Hashicorp.Terraform Microsoft.Sqlcmd
```

## Terraform and Azure setup

See [infra/README.md](infra/README.md).

## Running the app locally

### Configuring `.env`

```sh
cp .env.template .env
```

Replace `<password>` in `.env` with a password of 8+ characters from three of upper case, lower case, digits and
symbols, without `$` or `;`. To generate one in Git Bash:

```sh
echo "Aa1-$(openssl rand -base64 24 | tr -d '+/=')"
```

To change it later, run `just docker-reset-db`.

### Starting the stack

```sh
just docker-up          # SQL Server, Azurite, Service Bus emulator, migrations, then the API on http://localhost:9000
just docker-logs        # follow the API's logs; `just docker-logs migrations` for another service
just docker-down        # stop; keeps the database
just docker-reset-db    # delete the database and start again
```

`just` alone lists the recipes. Without `just`, run the commands from `justfile` (`docker compose …`).

To complete recipe names with Tab, add to your PowerShell profile (`notepad $PROFILE`):

```powershell
just --completions powershell | Out-String | Invoke-Expression
```

or to `~/.bashrc` (Git Bash also needs a `~/.bash_profile` containing `. ~/.bashrc`):

```sh
eval "$(just --completions bash)"
```

Try it with `curl http://localhost:9000/tasks` or the requests in `src/Api/Api.http`.

### Dev data

A new local database gets the rows in `src/Migrations/DevData`; an existing one is left alone. To get the latest:

```sh
just docker-reset-db
```

A task that changes the schema (`src/Migrations/Schema`) also updates the dev data:

1. On an up-to-date main, `just docker-reset-db`, then branch.
2. Add the migration scripts and run `just docker-up`.
3. Create the new data through the API (`src/Api/Api.http`, `curl`).
4. `just db-export-dev-data`, then review the diff in `src/Migrations/DevData`.
5. Run the tests: the GET endpoint snapshots now fail. Review each `.received.json` in
   `tests/Api.IntegrationTests/Features/Snapshots` and approve it by copying it over its `.approved.json`.

### Debugging

In VS Code, run **Containers: .NET Launch**. It starts the stack with a Debug build and attaches to the API container.

It needs the Linux .NET debugger in `~/.vsdbg/linux-x64/latest`. The Container Tools extension installs it the first
time; to install it yourself:

```powershell
Invoke-WebRequest https://aka.ms/getvsdbgps1 -OutFile "$env:TEMP\GetVsDbg.ps1"
& "$env:TEMP\GetVsDbg.ps1" -Version latest -RuntimeID linux-x64 -InstallPath "$HOME\.vsdbg\linux-x64\latest"
# macOS/Linux: curl -sSL https://aka.ms/getvsdbgsh | bash /dev/stdin -v latest -r linux-x64 -l ~/.vsdbg/linux-x64/latest
```

If VS Code tasks fail with `C:Users…docker.EXE: command not found`, set
`"terminal.integrated.automationProfile.windows": { "path": "pwsh.exe" }` in your user settings.

### Running outside the containers

```sh
cs='Server=localhost,1433;Database=Learning;User Id=sa;Password=<password>;TrustServerCertificate=True'
dotnet user-secrets --project src/Migrations set ConnectionStrings:Database "$cs"
dotnet user-secrets --project src/Migrations set EnsureDatabase true
dotnet user-secrets --project src/Migrations set LoadDevData true
dotnet user-secrets --project src/Api set ConnectionStrings:Database "$cs"

docker compose up -d --wait sql servicebus
dotnet run --project src/Migrations
dotnet run --project src/Api           # http://localhost:5126 (set Api_HostAddress in src/Api/Api.http)
```

### Running the heartbeat function

With the stack running (`just docker-up`), this runs `src/Functions/Heartbeat` every minute against the local
database:

```sh
just heartbeat-start
```

`POST /heartbeats` (`src/Api/Api.http`) queues a heartbeat on the local Service Bus emulator; the function writes its
row.

To debug it in VS Code, store the connection string once, then run **Attach to .NET Functions**:

```sh
cs='Server=localhost,1433;Database=Learning;User Id=sa;Password=<password>;TrustServerCertificate=True'
dotnet user-secrets --project src/Functions/Heartbeat set ConnectionStrings:Database "$cs"
```

## Running the tests

Docker must be running: the integration tests start their own SQL Server and Service Bus emulator containers.

```sh
dotnet test                                      # all tests
dotnet test --project tests/Api.Tests            # unit tests only (no Docker)
dotnet test --project tests/Api.IntegrationTests
```
