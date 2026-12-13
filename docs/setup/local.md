# Local setup

Use .NET 10 SDK, EF CLI 10.0.16 (update if already installed), Node 22.12+, SQL Server, Git and PowerShell. Run from repository root; no initial migrations need to be generated.

## 1. Prepare SQL and tooling

```powershell
dotnet --info
dotnet ef --version
node --version
dotnet dev-certs https --trust
$env:ConnectionStrings__CrateSync = 'Server=localhost;Database=CrateSync;Trusted_Connection=True;TrustServerCertificate=True;'
dotnet restore CrateSync.Platform.slnx
.\scripts\Update-Database.ps1
```

Use your actual instance; SQL authentication credentials belong in a local secret store or environment. TrustServerCertificate is for local testing only. Both backend hosts and migrations need the same DB. Stop hosts before migrations. For a fresh database use all contexts.

## 2. Bootstrap IdentityServer once

In the IdentityServer terminal set the same connection string and:

```powershell
$env:BootstrapSuperAdmin__Enabled = 'true'
$env:BootstrapSuperAdmin__UserName = 'localadmin'
$env:BootstrapSuperAdmin__Email = 'admin@cratesync.local'
$env:BootstrapSuperAdmin__Password = '<replace with a strong local password>'
dotnet run --project src/Host/CrateSync.Platform.IdentityServer --launch-profile CrateSync.Platform.IdentityServer
```

After successful account creation stop the host, set Enabled=false, remove the password variable, and restart normally. Never commit the password. Actual profile is CrateSync.Platform.IdentityServer, not https. Discovery: https://localhost:7201/.well-known/openid-configuration.

## 3. Start API and UI

In a separate terminal set the same connection string, then:

```powershell
dotnet run --project src/Host/CrateSync.Platform.Api --launch-profile https
```

In another terminal:

```powershell
cd src/Web/cratesync-web
npm install
npm run dev
```

Browse http://localhost:5173. Defaults: API https://localhost:7038; identity https://localhost:7201. To override, set API Identity__Authority and Web__BaseUrl; IdentityServer Clients__CrateSyncWeb__BaseUrl; SPA VITE_API_BASE_URL and VITE_IDENTITY_AUTHORITY in .env.local or shell before build. Origins must match exactly; no trailing slash for configured base origins.

## 4. Verify

```powershell
Invoke-RestMethod https://localhost:7201/health/ready
Invoke-RestMethod https://localhost:7038/health/ready
```

Sign in, create test organisation, provision user, manually share activation link, select tenant and verify /api/me. Readiness alone does not prove migrations or OIDC. Local processes under same OS account share default Data Protection key location; separate users/containers require a shared ring.

## 5. Optional report email

Leave Reports:Email:Enabled and Reports:Scheduling:Enabled false initially. For Titan use verified provider SMTP host/port/security and inject Username/Password securely. Enable organisation Settings > Report email; test recipient; Send Now before scheduling. Never use real customer data in dev.

## Troubleshooting

Connection string missing: set ConnectionStrings__CrateSync in each host shell. Build locked: stop only affected host(s). Invalid authority or redirects: check HTTPS certificate, exact origins, discovery issuer, browser URL. Migration errors: stop at first failure, inspect history and fix; do not delete migrations or blindly downgrade. Use [acceptance tests](../testing/dev-acceptance.md).
