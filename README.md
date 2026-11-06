# Learning

Practice repository for infrastructure as code for a multi-region web app on Azure: an ASP.NET Core API, the
Terraform for its Azure resources, and the Azure Pipelines that deploy it to dev and prod.

## Prerequisites

To run the app locally:

| Tool | Used for |
| --- | --- |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | SQL Server, migrations and the API in Docker Compose; the integration tests |
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | Building, testing, `dotnet format`, running outside the containers |
| [VS Code](https://code.visualstudio.com/) with the recommended extensions (`.vscode/extensions.json`) | Editing, debugging, `src/Api/Api.http` |
| [Git](https://git-scm.com/) (on Windows, with Git Bash) | Cloning; the shell commands in the READMEs |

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
winget install Docker.DockerDesktop Microsoft.DotNet.SDK.10 Microsoft.VisualStudioCode Git.Git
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

To change it later, run `docker compose down -v` (deletes the local database) and start again.

### Starting the stack

```sh
docker compose up -d --build     # SQL Server, migrations, then the API on http://localhost:9000
docker compose logs -f api
docker compose down              # stop; keeps the database
docker compose down -v           # stop and delete the database
```

Try it with `curl http://localhost:9000/tasks` or the requests in `src/Api/Api.http`.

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
dotnet user-secrets --project src/Api set ConnectionStrings:Database "$cs"

docker compose up -d --wait sql
dotnet run --project src/Migrations
dotnet run --project src/Api           # http://localhost:5126 (set Api_HostAddress in src/Api/Api.http)
```

## Running the tests

Docker must be running: the integration tests start their own SQL Server container.

```sh
dotnet test                                      # all tests
dotnet test --project tests/Api.Tests            # unit tests only (no Docker)
dotnet test --project tests/Api.IntegrationTests
```
