# Azure dev deployment runbook

Development/testing only; use synthetic data. No Azure resources were provisioned by this PR. Existing inventory supplied by the operator: South Africa North, SQL resource group FruitvibeSQL, server cratesync, dev database cratesync-dev, production database cratesync-prod. Both databases are General Purpose serverless. Do not modify production. F1 regional availability and quotas remain to be confirmed.

## 1. Hosting and cost

- One Linux F1 App Service plan, two .NET 10 apps (API and IdentityServer).
- Azure Static Web Apps Free for the Vue SPA.
- Existing cratesync-dev SQL database shared by both hosts.
- App Service Environment variables for backend configuration and secrets.
- No Blob Storage, Key Vault, separate App Configuration, Application Insights, Redis, new database or paid hosting fallback.
- Duende development/testing use only; review licensing before real production traffic. Manual signing certificate avoids depending on automatic key management.
- F1 has CPU/memory quotas and cold starts; no Always On. SQL compute/storage may incur charges. Outbox polling and token cleanup can prevent SQL auto-pause while hosts run. Keep outbox enabled for business correctness; stop both apps when not testing. Do not treat F1 as production hosting.

## 2. Provision free hosting

From repository root, in PowerShell with authenticated Azure CLI:

```powershell
az account show -o table
az appservice list-locations --sku F1 --linux-workers-enabled -o table
.\scripts\azure\Provision-Dev.ps1 -SubscriptionId '<approved-subscription-id>' -WhatIf
.\scripts\azure\Provision-Dev.ps1 -SubscriptionId '<approved-subscription-id>'
```

The script checks selected subscription, regional F1 availability and existing plan SKU, creates only the free backend plan and two HTTPS-only apps. Override names if unavailable. No automatic paid fallback. Verify actual hostnames in Azure. Create the Static Web App separately in the portal on the Free tier; select manual/other deployment to avoid a duplicate GitHub workflow. Record its actual HTTPS origin.

```powershell
.\scripts\azure\Configure-Dev.ps1 -SubscriptionId '<approved-subscription-id>' -WebOrigin 'https://<actual-static-web-app-hostname>'
```

This configures non-secret settings only. Azure portal: each App Service > Settings > Environment variables. App settings override JSON defaults using double underscores. Changes restart the app. Restrict access to configuration through Azure RBAC. Never paste secret values in chat, commit them, or print them in CLI output.

## 3. Application settings

| Host | Setting | Value |
| --- | --- | --- |
| Both | ASPNETCORE_ENVIRONMENT | Staging |
| Both | ASPNETCORE_FORWARDEDHEADERS_ENABLED | true on Azure App Service only |
| Both | AllowedHosts | Actual respective App Service hostname |
| Both | ConnectionStrings__CrateSync | Approved dev SQL connection string |
| Both | DataProtection__UseSqlKeyRing | true |
| Both | DataProtection__Certificate__PfxBase64 | Same password-protected RSA PFX, base64 encoded |
| Both | DataProtection__Certificate__Password | Same PFX password |
| API | Identity__Authority | Actual identity HTTPS origin |
| API | Identity__Audience | cratesync.api |
| API | Web__BaseUrl | Actual SPA HTTPS origin |
| API | Reports__Email__Enabled | false |
| API | Reports__Scheduling__Enabled | false |
| API | Swagger__Enabled | false |
| Identity | Clients__CrateSyncWeb__BaseUrl | Actual SPA HTTPS origin |
| Identity | IdentityServer__UseConfiguredSigningCertificate | true |
| Identity | IdentityServer__SigningCertificate__PfxBase64 | Separate RSA signing PFX, base64 encoded |
| Identity | IdentityServer__SigningCertificate__Password | Signing PFX password |
| Identity | BootstrapSuperAdmin__Enabled | false except one-time bootstrap |
| SPA build | VITE_API_BASE_URL | Actual API HTTPS origin |
| SPA build | VITE_IDENTITY_AUTHORITY | Actual identity HTTPS origin |
| SPA build | VITE_IDLE_TIMEOUT_MINUTES | 2 (default; positive minutes, max 1440) |

The SPA signs out after the configured period without browser interaction; the timer survives reloads in the same tab, and background requests do not reset it. Expired tokens that cannot be renewed and API 401 responses for the current token also trigger sign-out and interactive login. HTTP 403 remains a permission error. The inactivity timeout is a client-side policy, not server-side revocation of already-issued access tokens (currently valid for 15 minutes). Unsaved forms are not retained on sign-out. Changing the VITE timeout requires rebuilding the SPA.

Use exact origins without trailing slash. The forwarded headers environment flag is intended for Azure's reverse proxy; do not use on a directly exposed Kestrel host. Verify discovery issuer, HTTPS scheme and forwarded headers behavior after deployment. No secrets in VITE variables: frontend values are public.

## 4. Certificates and database preparation

Create two separate RSA certificates for dev (one shared Data Protection encryption certificate, one IdentityServer signing certificate). No purchased TLS certificate is required. On a secure Windows machine, use PowerShell New-SelfSignedCertificate with RSA 3072, SHA256, exportable key, appropriate KeyEncipherment or DigitalSignature key usage, and a short development validity period. Export each with Export-PfxCertificate using separate strong passwords from Read-Host -AsSecureString. Convert each PFX to base64 using [Convert]::ToBase64String([IO.File]::ReadAllBytes(path)); transfer securely into the corresponding App Service settings without logging the value. Keep encrypted backups outside the repository. Base64 is encoding, not encryption.

Both apps must use the same Data Protection certificate and SQL key ring; only IdentityServer gets the signing certificate. Do not replace the encryption certificate or delete old keys casually: existing activation tokens and cookies may become unreadable. Manual signing rotation requires a planned overlap/validation-key strategy; not automated in this PR. Check certificate expiry before deployment. Local Development defaults remain unchanged.

Confirm restricted SQL firewall access from both apps and migration runner. The existing AllowAllWindowsAzureIps rule is broad; review dependencies before changing the server-wide rule. Use dedicated dev runtime principals with minimum permissions, encrypted connections and normal certificate validation. Do not use the server administrator for app runtime.

Before either host starts, run EF migrations from a trusted machine against cratesync-dev only, using a migration principal. Supply connection string securely via environment variable, never source control:

```powershell
pwsh -NoProfile -File ./scripts/Update-Database.ps1 -Environment Staging -Check
pwsh -NoProfile -File ./scripts/Update-Database.ps1 -Environment Staging
```

The SQL key repository is outside the EF model. Execute scripts/azure/Initialize-DataProtection.sql explicitly against cratesync-dev (it refuses other databases). Grant SELECT and INSERT on identity.DataProtectionKeys to both runtime principals. Do not grant deletion or clear existing keys. Verify migrations and key table exist before application deployment. Do not run concurrent migrations or destructive integration tests against shared Azure dev.

## 5. Deploy manually through GitHub Actions

Use repository-level Actions configuration; the deployment job does not reference a GitHub environment. Protect develop with branch rules and restrict repository write access. Configure Entra workload identity federation with subject repo:ManikantaMundru/CrateSync.Platform:ref:refs/heads/develop and audience api://AzureADTokenExchange; grant the deployment identity only the rights required to deploy to the two dev apps (e.g. Website Contributor scoped to each). No subscription Owner role needed for CI/CD. Do not grant access to production.

Repository Actions variables: AZURE_CLIENT_ID, AZURE_TENANT_ID, AZURE_SUBSCRIPTION_ID, AZURE_API_APP, AZURE_IDENTITY_APP, VITE_API_BASE_URL, VITE_IDENTITY_AUTHORITY.
Repository Actions secret: AZURE_STATIC_WEB_APPS_API_TOKEN (from the Free Static Web App). SQL and certificate secrets remain in App Service, not GitHub.

Before running the updated workflow, add the branch-scoped federated credential to the existing deployment app registration. After successful validation, remove the obsolete environment-scoped credential if no other workflow uses it. Repository secrets are available to eligible repository workflows, not restricted to a deployment environment. The azure-dev workflow is manual dispatch only on develop. It builds both hosts and SPA then deploys IdentityServer, API and built dist. It neither provisions infrastructure nor runs database migrations. It uses npm install because no package-lock.json is checked in at the expected path; generate and review a lockfile later for reproducible npm ci. Verify workflow permissions and GitHub Actions allowance before running. Do not dispatch until the configuration and database steps are complete.

For local/manual publish, dotnet publish each host in Release, zip the contents and use az webapp deploy --type zip with the approved dev app names. Build the SPA with npm install and npm run build after setting the two public VITE variables.

## 6. Acceptance and rollback

- Check /health, /health/ready and IdentityServer /.well-known/openid-configuration. Readiness tests SQL connectivity only; paused SQL may take longer than its five-second timeout, so retry after warm-up.
- Verify HTTPS and exact discovery issuer, PKCE callbacks, CORS, tenant roles and activation tokens across both apps. Restart each app and confirm signing key ID remains stable and pre-restart activation tokens still validate.
- Bootstrap the first SuperAdmin using temporary App Service settings, then disable bootstrap and remove its password. Leave SMTP and scheduling disabled.
- Follow ../testing/dev-acceptance.md. Use built-in App Service log stream without sensitive payloads. Check credit balance and SQL compute usage.
- Keep deployment artifacts and previous commit SHA. Roll back only if schema remains compatible; preserve key material and migration history.

Builds, workflow, SQL initialization and deployed restart behavior must be verified before declaring readiness. No Azure deployment has been performed.

References: [ASP.NET Core Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview), [forwarded headers](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer), [Duende signing keys](https://docs.duendesoftware.com/identityserver/fundamentals/key-management/), [App Service configuration](https://learn.microsoft.com/en-us/azure/app-service/configure-common).
