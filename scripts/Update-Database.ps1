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

    # EF migration list --json provides applied flags without changing the database.
    function Get-MigrationState($target) {
        $output = & dotnet ef migrations list --json --project $target.Project --startup-project $target.Startup --context $target.Context --no-build -- --environment $Environment
        if ($LASTEXITCODE -ne 0) {
            throw "Cannot inspect migrations for $($target.Context)."
        }

        $raw = $output -join [Environment]::NewLine
        # EF CLI can print informational messages before the JSON array.
        $json = [regex]::Match($raw, '(?ms)^\s*\[\s*(?:\{.*?\}\s*)?\]\s*
            throw "No migration JSON returned for $($target.Context)."
        }
        $state = @($json.Value | ConvertFrom-Json)
        if (@($state | Where-Object { $null -eq $_.applied }).Count -gt 0) {
            throw "Cannot determine applied migrations for $($target.Context). Check database connectivity."
        }
        return $state
    }

    function Invoke-Migration($target, [string] $Migration = '') {
        Write-Host "Processing $($target.Context) ($Environment) $Migration..."
        $operation = @('database', 'update')
        if ($Migration) {
            $operation += $Migration
        }
        & dotnet ef @operation --project $target.Project --startup-project $target.Startup --context $target.Context --no-build -- --environment $Environment
        if ($LASTEXITCODE -ne 0) {
            throw "Migration command failed for $($target.Context). Remaining contexts were not processed."
        }
        Write-Host "Completed $($target.Context)."
    }

    $inventory = $targets | Where-Object { $_.Module -eq 'Inventory' }
    $sales = $targets | Where-Object { $_.Module -eq 'Sales' }
    $prerequisite = '20261125220000_AddStockAgeing'

    foreach ($target in $targets) {
        if ($Check) {
            Write-Host "Inspecting $($target.Context)..."
            & dotnet ef migrations list --project $target.Project --startup-project $target.Startup --context $target.Context --no-build -- --environment $Environment
            if ($LASTEXITCODE -ne 0) {
                throw "Migration inspection failed for $($target.Context)."
            }
            continue
        }

        if ($target.Module -eq 'Inventory' -and $sales) {
            # Fresh databases need Inventory origin before Sales backfill, then
            # Sales batch snapshots before later Inventory reconciliation.
            $state = @(Get-MigrationState $inventory)
            $stage = @($state | Where-Object { $_.id -eq $prerequisite })
            if ($stage.Count -ne 1) {
                throw "Inventory prerequisite migration $prerequisite was not found."
            }
            if (-not $stage[0].applied) {
                if (@($state | Where-Object { $_.applied -and $_.id -gt $prerequisite }).Count -gt 0) {
                    throw 'Inventory migration history is inconsistent. Refusing to downgrade.'
                }
                Invoke-Migration $inventory $prerequisite
            }
            continue
        }

        Invoke-Migration $target

        if ($target.Module -eq 'Sales' -and $inventory) {
            Invoke-Migration $inventory
        }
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
)
        if (-not $json.Success) {
            throw "No migration JSON returned for $($target.Context)."
        }
        $state = @($raw.Substring($first, $last - $first + 1) | ConvertFrom-Json)
        if (@($state | Where-Object { $null -eq $_.applied }).Count -gt 0) {
            throw "Cannot determine applied migrations for $($target.Context). Check database connectivity."
        }
        return $state
    }

    function Invoke-Migration($target, [string] $Migration = '') {
        Write-Host "Processing $($target.Context) ($Environment) $Migration..."
        $operation = @('database', 'update')
        if ($Migration) {
            $operation += $Migration
        }
        & dotnet ef @operation --project $target.Project --startup-project $target.Startup --context $target.Context --no-build -- --environment $Environment
        if ($LASTEXITCODE -ne 0) {
            throw "Migration command failed for $($target.Context). Remaining contexts were not processed."
        }
        Write-Host "Completed $($target.Context)."
    }

    $inventory = $targets | Where-Object { $_.Module -eq 'Inventory' }
    $sales = $targets | Where-Object { $_.Module -eq 'Sales' }
    $prerequisite = '20261125220000_AddStockAgeing'

    foreach ($target in $targets) {
        if ($Check) {
            Write-Host "Inspecting $($target.Context)..."
            & dotnet ef migrations list --project $target.Project --startup-project $target.Startup --context $target.Context --no-build -- --environment $Environment
            if ($LASTEXITCODE -ne 0) {
                throw "Migration inspection failed for $($target.Context)."
            }
            continue
        }

        if ($target.Module -eq 'Inventory' -and $sales) {
            # Fresh databases need Inventory origin before Sales backfill, then
            # Sales batch snapshots before later Inventory reconciliation.
            $state = @(Get-MigrationState $inventory)
            $stage = @($state | Where-Object { $_.id -eq $prerequisite })
            if ($stage.Count -ne 1) {
                throw "Inventory prerequisite migration $prerequisite was not found."
            }
            if (-not $stage[0].applied) {
                if (@($state | Where-Object { $_.applied -and $_.id -gt $prerequisite }).Count -gt 0) {
                    throw 'Inventory migration history is inconsistent. Refusing to downgrade.'
                }
                Invoke-Migration $inventory $prerequisite
            }
            continue
        }

        Invoke-Migration $target

        if ($target.Module -eq 'Sales' -and $inventory) {
            Invoke-Migration $inventory
        }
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
