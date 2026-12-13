# CrateSync Platform

Multi-tenant fruit import, warehousing, inventory, sales, invoicing, finance and reporting platform.

## Start here

| Audience | Guide |
| --- | --- |
| Developers | [Local setup](docs/setup/local.md), [Docker-assisted setup](docs/setup/docker.md) |
| AI assistants | [AGENTS.md](AGENTS.md), [architecture](docs/architecture/system.md), [engineering conventions](docs/engineering/conventions.md) |
| Database engineers | [Database relationships](docs/architecture/database-relationships.md) |
| Testers and operators | [Usage guide](src/Web/cratesync-web/src/docs/usage.md), [Azure dev runbook](docs/deployment/azure-dev.md), [acceptance testing](docs/testing/dev-acceptance.md) |
| Reporting | [Reports architecture](docs/architecture/reports.md) |

## Stack and topology

.NET 10 ASP.NET Core API, separate Duende IdentityServer, Vue 3/TypeScript/CoreUI portal, SQL Server, EF Core writes, Dapper reads, MediatR, FluentValidation, xUnit v3, ClosedXML, MailKit and QuestPDF. Package versions are centrally managed in Directory.Packages.props. See the solution file for project boundaries. No Redis in V1.

Both hosts use **one shared SQL database** (ConnectionStrings:CrateSync). Modules own schemas and migration histories; splitting Identity into a different database is not supported by the current code. The SPA uses OIDC authorization code + PKCE.

## Quick start (Windows PowerShell)

Install .NET 10 SDK, matching EF CLI, Node 22.12+, SQL Server, Git and PowerShell. Clone the repository and run from its root:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.16
dotnet dev-certs https --trust
dotnet restore CrateSync.Platform.slnx
dotnet build CrateSync.Platform.slnx --no-restore
$env:ConnectionStrings__CrateSync = 'Server=localhost;Database=CrateSync;Trusted_Connection=True;TrustServerCertificate=True;'
.\scripts\Update-Database.ps1
```

If EF CLI is installed, use dotnet tool update instead. Set the connection string in **each** new terminal or use local secret configuration. Never commit credentials. See local setup guide for first SuperAdmin bootstrap.

Run in separate terminals:

```powershell
dotnet run --project src/Host/CrateSync.Platform.IdentityServer --launch-profile CrateSync.Platform.IdentityServer
dotnet run --project src/Host/CrateSync.Platform.Api --launch-profile https
```

```powershell
cd src/Web/cratesync-web
npm install
npm run dev
```

| Service | Local URL |
| --- | --- |
| Portal | http://localhost:5173 |
| API | https://localhost:7038 |
| IdentityServer | https://localhost:7201 |
| API Swagger (Development) | https://localhost:7038/swagger/index.html |
| OIDC discovery | https://localhost:7201/.well-known/openid-configuration |

Both hosts expose /health and /health/ready; readiness tests SQL connectivity only. Controllers require authentication, and tenant endpoints require a selected tenant. Do not use anonymous operational examples or invent tenant headers.

## Migrations

The checked-in migrations are authoritative. Do not regenerate initial migrations. Stop affected hosts before using the runner:

```powershell
.\scripts\Update-Database.ps1 -Check
.\scripts\Update-Database.ps1 -Scope Api
.\scripts\Update-Database.ps1 -Scope Identity
.\scripts\Update-Database.ps1 -Module Reports
```

For a fresh DB run the full scope. The runner handles Inventory/Sales ordering; subset updates assume prerequisites are installed. API does not automatically migrate on startup. IdentityServer can remain running for compatible API-only changes.

## Tests and contribution

Use feature branches targeting develop; keep PRs small, review security and migration implications, and state what was actually tested. See [conventions](docs/engineering/conventions.md). Integration tests create a disposable uniquely named SQL database using CRATESYNC_TEST_CONNECTION_STRING or LocalDB. Never point destructive tests at shared dev or production data. See [acceptance plan](docs/testing/dev-acceptance.md).

## Deployment

See [Azure dev runbook](docs/deployment/azure-dev.md). Shared Data Protection keys, durable signing keys, HTTPS, database network access and exact OIDC origins must be verified before external testing. Email and scheduling remain disabled until explicit acceptance.
