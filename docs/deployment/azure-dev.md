# Azure dev deployment runbook

Status: deployment plan, not executed. Existing Azure subscription, SQL databases, resource names, region, quotas and startup credit balance have not been inspected. Confirm targets before provisioning. Use synthetic data. This runbook does not authorize creation of paid resources.

## Recommended topology

- One Azure App Service plan (Linux Basic B1 to start, verify availability/capacity and current price), two web apps on the same plan: API and IdentityServer, HTTPS only, .NET 10 runtime. Scale only if measured demand warrants it.
- Azure Static Web Apps for the Vue dist build; use a Free plan for initial testing if appropriate, or an approved tier. Use SPA navigation fallback.
- One existing Azure SQL database shared by both hosts, all module schemas. Keep the second database untouched for now. Do not split identity and operations: both hosts currently read the same database.
- Shared Data Protection key ring in private Azure Blob Storage, encrypted with Key Vault key, both app managed identities authorized with minimum scope; durable IdentityServer signing keys. App Service defaults alone do not share keys between apps.
- Application logs/monitoring with capped retention and no sensitive request data. Configure budget alerts and check credit expiry; credits are not a reason to overprovision.

## 1. Inventory (read-only)

Install Azure CLI and sign in interactively on your machine. Select the startup-credit subscription explicitly.

```powershell
az login
az account list --query "[].{Name:name,Id:id,State:state}" -o table
az account set --subscription '<approved-subscription-id>'
az group list --query "[].{Name:name,Region:location}" -o table
az sql server list --query "[].{Name:name,ResourceGroup:resourceGroup,Region:location,Fqdn:fullyQualifiedDomainName}" -o table
az sql db list -g '<sql-resource-group>' -s '<sql-server-name>' --query "[].{Name:name,Status:status,Edition:sku.tier}" -o table
az webapp list --query "[].{Name:name,Group:resourceGroup,Host:defaultHostName}" -o table
az appservice plan list -o table
az staticwebapp list -o table
az webapp list-runtimes --os linux
```

Confirm selected database, resource group, region, app names, existing resources and cost. Never paste passwords or connection strings in chat or commit them. Confirm Azure SQL connectivity from deployment runner and both web apps, use restricted firewall/private connectivity; do not broadly open SQL to the Internet.

## 2. Provision only approved resources

Use portal or Azure CLI after confirming budget and names. Example commands (replace placeholders; no resources have been created):

```powershell
$rg = '<existing-approved-resource-group>'
$region = '<approved-region>'
$plan = '<dev-plan-name>'
$api = '<globally-unique-api-app-name>'
$id = '<globally-unique-identity-app-name>'
az appservice plan create -g $rg -n $plan -l $region --is-linux --sku B1
az webapp create -g $rg -p $plan -n $api --runtime 'DOTNETCORE:10.0'
az webapp create -g $rg -p $plan -n $id --runtime 'DOTNETCORE:10.0'
az webapp update -g $rg -n $api --https-only true
az webapp update -g $rg -n $id --https-only true
az webapp config set -g $rg -n $api --always-on true
az webapp config set -g $rg -n $id --always-on true
```

Verify runtime string using list-runtimes first; reuse existing compatible resources rather than creating duplicates. Create Static Web App via portal, choose GitHub repository and develop branch with app location src/Web/cratesync-web, output location dist, no managed API location. Review generated workflow before allowing deployments; set VITE variables at build time. The repository includes SPA fallback config. Use actual default host names returned by Azure (do not assume host suffix).

## 3. Required deployment configuration

| Component | Setting | Value |
| --- | --- | --- |
| Both hosts | ASPNETCORE_ENVIRONMENT | Staging |
| Both hosts | ConnectionStrings__CrateSync | Same approved Azure SQL connection, securely injected |
| API | Identity__Authority | Actual public HTTPS IdentityServer origin |
| API | Identity__Audience | cratesync.api |
| API | Web__BaseUrl | Actual public HTTPS SPA origin |
| IdentityServer | Clients__CrateSyncWeb__BaseUrl | Same SPA origin |
| SPA build | VITE_API_BASE_URL | Actual public HTTPS API origin |
| SPA build | VITE_IDENTITY_AUTHORITY | Actual public HTTPS IdentityServer origin |
| API | Reports__Email__Enabled | false |
| API | Reports__Scheduling__Enabled | false |
| API | Swagger__Enabled | false |
| IdentityServer | BootstrapSuperAdmin__Enabled | false except controlled initial bootstrap |

Use Azure App Service settings/Key Vault references, managed identity where supported, no plaintext secrets in source. SQL connection requires encryption and normal certificate validation. Check QuestPDF and Duende license eligibility and configuration. Confirm exact OIDC callback, silent callback, logout and CORS origins. Validate forwarded headers/trusted proxy behavior and discovery issuer behind App Service.

**Deployment blocker:** current repository only sets shared Data Protection application name, not a shared key storage provider. Before publishing for real user activation, implement Blob Storage + Key Vault shared key ring using managed identities or another approved durable provider; configure signing key persistence and verify restart. This is a separate deployment-hardening change, not a business feature. Do not disable TLS or use development signing credentials on Azure.

## 4. Migrations

Review backups/restore point and existing schema before applying. Use dedicated migration principal with required DDL rights and a single migration runner from an authorized machine. Set ConnectionStrings__CrateSync to the approved shared Azure SQL database securely in the shell. Stop affected hosts for incompatible changes, keep SMTP/scheduling disabled, then:

```powershell
pwsh -NoProfile -File ./scripts/Update-Database.ps1 -Environment Staging -Check
pwsh -NoProfile -File ./scripts/Update-Database.ps1 -Environment Staging
```

Do not run against both databases automatically. No concurrent migration jobs. Check all contexts and preserve migration history. Separate the runtime principal from DDL permissions if feasible.

## 5. Build and deploy

Only after configuration blockers resolved and target approved:

```powershell
dotnet publish src/Host/CrateSync.Platform.Api -c Release -o ./artifacts/api
dotnet publish src/Host/CrateSync.Platform.IdentityServer -c Release -o ./artifacts/identity
Compress-Archive -Path ./artifacts/api/* -DestinationPath ./artifacts/api.zip -Force
Compress-Archive -Path ./artifacts/identity/* -DestinationPath ./artifacts/identity.zip -Force
az webapp deploy -g $rg -n $id --src-path ./artifacts/identity.zip --type zip
az webapp deploy -g $rg -n $api --src-path ./artifacts/api.zip --type zip
```

Build SPA with actual VITE_API_BASE_URL/VITE_IDENTITY_AUTHORITY, npm install and npm run build; deploy dist through reviewed Static Web Apps workflow. Set deployment secrets in GitHub Actions, not YAML values. Bootstrap first SuperAdmin via secure temporary settings, remove password/disable bootstrap immediately after success. Verify both readiness endpoints and OIDC discovery, then follow dev-acceptance.md. Do not enable live reports until approved test recipients are configured.

## 6. Operations and rollback

Record commit SHA, app URLs, database name, schema migration list and deployment result. Keep prior publish artifacts. Roll back application only if schema remains compatible; do not blindly reverse EF migrations. Disable scheduling/email during incident investigation. Set Azure budget alerts at appropriate thresholds and review actual usage/credit balance; alerts do not hard-cap spend.

References: [App Service .NET](https://learn.microsoft.com/en-us/azure/app-service/quickstart-dotnetcore), [Azure SQL and App Service](https://learn.microsoft.com/en-us/azure/app-service/tutorial-dotnetcore-sqldb-app), [shared Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview), [Static Web Apps routing](https://learn.microsoft.com/en-us/azure/static-web-apps/configuration).
