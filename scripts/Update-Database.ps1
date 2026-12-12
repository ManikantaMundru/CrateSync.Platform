[CmdletBinding()]
param(
    [ValidateSet('Development', 'Staging', 'Production')]
    [string] $Environment = 'Development',

    [switch] $Check
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$api = 'src/Host/CrateSync.Platform.Api'
$identityServer = 'src/Host/CrateSync.Platform.IdentityServer'

$targets = @(
    @{ Module = 'Tenancy'; Context = 'TenancyDbContext' }
    @{ Module = 'Identity'; Context = 'CrateSyncIdentityDbContext'; Startup = $identityServer }
    @{ Context = 'PersistedGrantDbContext'; Project = $identityServer; Startup = $identityServer }
    @{ Module = 'Catalog'; Context = 'CatalogDbContext' }
    @{ Module = 'TradingPartners'; Context = 'TradingPartnersDbContext' }
    @{ Module = 'Warehousing'; Context = 'WarehousingDbContext' }
    @{ Module = 'InboundLogistics'; Context = 'InboundLogisticsDbContext' }
    @{ Module = 'Inventory'; Context = 'InventoryDbContext' }
    @{ Module = 'Sales'; Context = 'SalesDbContext' }
    @{ Module = 'Finance'; Context = 'FinanceDbContext' }
    @{ Module = 'Invoicing'; Context = 'InvoicingDbContext' }
)

if ($Environment -ne 'Development' -and
    [string]::IsNullOrWhiteSpace($env:ConnectionStrings__CrateSync)) {
    throw 'Set ConnectionStrings__CrateSync explicitly for non-development deployments.'
}

$previousAspNetEnvironment = $env:ASPNETCORE_ENVIRONMENT
$previousDotNetEnvironment = $env:DOTNET_ENVIRONMENT

Push-Location $root

try {
    $env:ASPNETCORE_ENVIRONMENT = $Environment
    $env:DOTNET_ENVIRONMENT = $Environment

    & dotnet ef --version
    if ($LASTEXITCODE -ne 0) {
        throw 'Install the repository-compatible EF Core CLI before running migrations.'
    }

    foreach ($target in $targets) {
        $project = $target.Project
        if (-not $project) {
            $module = $target.Module
            $project = "src/Modules/$module/CrateSync.Platform.$module.Infrastructure"
        }

        $startup = $target.Startup
        if (-not $startup) {
            $startup = $api
        }

        if (-not (Test-Path $project) -or -not (Test-Path $startup)) {
            throw "Missing project for $($target.Context)."
        }
    }

    & dotnet build CrateSync.Platform.slnx
    if ($LASTEXITCODE -ne 0) {
        throw 'Solution build failed. No migrations were applied.'
    }

    foreach ($target in $targets) {
        $project = $target.Project
        if (-not $project) {
            $module = $target.Module
            $project = "src/Modules/$module/CrateSync.Platform.$module.Infrastructure"
        }

        $startup = $target.Startup
        if (-not $startup) {
            $startup = $api
        }

        $context = $target.Context
        Write-Host "Processing $context ($Environment)..."

        $operation = @('database', 'update')
        if ($Check) {
            $operation = @('migrations', 'list')
        }

        & dotnet ef @operation --project $project --startup-project $startup --context $context --no-build -- --environment $Environment

        if ($LASTEXITCODE -ne 0) {
            throw "Migration command failed for $context. Remaining contexts were not processed."
        }

        Write-Host "Completed $context."
    }

    if ($Check) {
        Write-Host 'Migration inspection completed. No updates requested.'
    }
    else {
        Write-Host 'All database migration commands completed successfully.'
    }
}
finally {
    $env:ASPNETCORE_ENVIRONMENT = $previousAspNetEnvironment
    $env:DOTNET_ENVIRONMENT = $previousDotNetEnvironment
    Pop-Location
}
