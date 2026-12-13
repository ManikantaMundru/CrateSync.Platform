# Docker-assisted local setup

The supported documented approach for this freeze is SQL Server in Docker, with API, IdentityServer and Vue running normally on the host. This avoids container/browser OIDC hostname and TLS mismatches and preserves the local shared Data Protection key ring. No all-container Compose stack currently exists in the repository; do not assume docker compose up starts the three application components.

## SQL Server container (developer machine)

Docker Desktop/Linux containers on supported x86-64 hardware. Use a strong disposable password; do not save it in source control. SQL Server Developer edition is for non-production use only.

```powershell
$env:MSSQL_SA_PASSWORD = '<strong disposable password>'
docker volume create cratesync-local-sql
docker run -d --name cratesync-local-sql -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e MSSQL_SA_PASSWORD -p 127.0.0.1:1433:1433 -v cratesync-local-sql:/var/opt/mssql mcr.microsoft.com/mssql/server:2022-latest
docker logs cratesync-local-sql
$env:ConnectionStrings__CrateSync = "Server=localhost,1433;Database=CrateSync;User ID=sa;Password=$($env:MSSQL_SA_PASSWORD);Encrypt=True;TrustServerCertificate=True;"
.\scripts\Update-Database.ps1
```

Wait for SQL to be ready before migrations. Keep the connection string in each host terminal. Follow [local setup](local.md) to bootstrap and run IdentityServer, API and UI. The same URLs apply. For repeated runs use docker start cratesync-local-sql; stop with docker stop cratesync-local-sql. Removing the container is not the same as removing its persistent volume. Do not delete the volume unless deliberately resetting disposable data.

## All-container deployment (design, not implemented)

A full stack must build separate .NET publish images and a static Vue build. API must resolve the browser-visible HTTPS IdentityServer authority with a trusted cert; using an internal service name as public issuer breaks token validation. Use a common reverse proxy or DNS with matching internal/external issuer, explicit TLS, SPA history fallback, shared persistent Data Protection keys, durable IdentityServer signing and one SQL database. Do not disable certificate validation, secure cookies or issuer validation to make it work. Run migrations as a separate one-off job before hosts, inject secrets, and gate email. Full Dockerfiles/Compose and validation are intentionally deferred during the local environment freeze.
