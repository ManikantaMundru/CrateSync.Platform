[CmdletBinding()]
param(
    [ValidateSet('Development', 'Staging', 'Production')]
    [string] $Environment = 'Development',

    [ValidateSet('All', 'Api', 'Identity')]
    [string] $Scope = 'All',

    [ValidateSet('Tenancy', 'Identity', 'IdentityServer', 'Catalog', 'TradingPartners',
        'Warehousing', 'InboundLogistics', 'Inventory', 'Sales', 'Finance', 'Invoicing')]
    [string[]] $Module,

    [switch] $Check
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$api = 'src/Host/CrateSync.Platform.Api'
$identityServer = 'src/Host/CrateSync.Platform.IdentityServer'

$targets = @(
    @{ Module = 'Tenancy'; Context = 'TenancyDbContext' }
    @{ Module = 'Identity'; Context = 'CrateSyncIdentityDbContext'; Startup = $identityServer }
    @{ Module = 'IdentityServer'; Context = 'PersistedGrantDbContext'; Project = $identityServer; Startup = $identityServer }
    @{ Module = 'Catalog'; Context = 'CatalogDbContext' }
    @{ Module = 'TradingPartners'; Context = 'TradingPartnersDbContext' }
    @{ Module = 'Warehousing'; Context = 'WarehousingDbContext' }
    @{ Module = 'InboundLogistics'; Context = 'InboundLogisticsDbContext' }
    @{ Module = 'Inventory'; Context = 'InventoryDbContext' }
    @{ Module = 'Sales'; Context = 'SalesDbContext' }
    @{ Module = 'Finance'; Context = 'FinanceDbContext' }
    @{ Module = 'Invoicing'; Context = 'InvoicingDbContext' }
)

# Select contexts without building the other host or any test projects.
$targets = @($targets | Where-Object {
    ($Scope -eq 'All' -or
        ($Scope -eq 'Identity' -and $_.Startup -eq $identityServer) -or
        ($Scope -eq 'Api' -and -not $_.Startup)) -and
    (-not $Module -or $_.Module -in $Module)
})

if ($Module) {
    $selectedModules = @($targets | ForEach-Object { $_.Module })
    $excluded = @($Module | Where-Object { $_ -notin $selectedModules })
    if ($excluded.Count -gt 0) {
        throw "Modules outside the selected scope: $($excluded -join ', ')."
    }
}

$targets = @($targets | ForEach-Object {
    $target = $_
    $project = $target.Project
    if (-not $project) {
        $name = $target.Module
        $project = "src/Modules/$name/CrateSync.Platform.$name.Infrastructure"
    }

    $startup = $target.Startup
    if (-not $startup) {
        $startup = $api
    }

    @{
        Module = $target.Module
        Context = $target.Context
        Project = $project
        Startup = $startup
    }
})

$startups = @($targets | ForEach-Object { $_.Startup } | Select-Object -Unique)

if ($targets.Count -eq 0) {
    throw 'No migration contexts selected.'
}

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
        if (-not (Test-Path $target.Project) -or -not (Test-Path $target.Startup)) {
            throw "Missing project for $($target.Context)."
        }
    }

    # Native apphost processes lock their own output DLLs on Windows.
    # Do not terminate applications automatically or check unselected hosts.
    $hostNames = @($startups | ForEach-Object { Split-Path $_ -Leaf })
    $running = @(Get-Process -Name $hostNames -ErrorAction SilentlyContinue)
    if ($running.Count -gt 0) {
        $names = $running | ForEach-Object { "$($_.ProcessName) (PID $($_.Id))" }
        throw "Stop the selected running hosts before building: $($names -join ', '). No migrations were applied."
    }

    Write-Host "Selected contexts: $(($targets | ForEach-Object { $_.Context }) -join ', ')"

    foreach ($startup in $startups) {
        Write-Host "Building $startup..."
        & dotnet build $startup
        if ($LASTEXITCODE -ne 0) {
            throw "Build failed for $startup. Check whether the selected host is running (including via dotnet). No migrations were applied."
        }
    }

    foreach ($target in $targets) {
        $project = $target.Project
        $startup = $target.Startup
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
