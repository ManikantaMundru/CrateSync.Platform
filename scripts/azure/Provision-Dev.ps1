# Requires Azure CLI and an existing subscription selected by the operator.
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$SubscriptionId,
    [string]$ResourceGroup = 'rg-cratesync-dev',
    [string]$Region = 'southafricanorth',
    [string]$Plan = 'asp-cratesync-dev',
    [string]$Api = 'cratesync-dev-api',
    [string]$Identity = 'cratesync-dev-identity'
)

$ErrorActionPreference = 'Stop'

function Invoke-Azure {
    # Keep this a simple function: advanced parameter binding intercepts
    # native Azure CLI flags such as -o, -g and -n in Windows PowerShell.
    $cliArguments = $args
    & az @cliArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Azure CLI failed: $($cliArguments[0..1] -join ' ')"
    }
}

$current = Invoke-Azure account show --query id -o tsv
if ($current -ne $SubscriptionId) {
    throw 'Select the approved subscription using az account set first.'
}
$locations = Invoke-Azure appservice list-locations --sku F1 --linux-workers-enabled --query '[].name' -o tsv
$normalized = @($locations | ForEach-Object { ($_ -replace ' ', '').ToLowerInvariant() })
if ($Region.ToLowerInvariant() -notin $normalized) {
    throw 'Free Linux F1 is not listed in the requested region. No paid fallback.'
}
if ($Api -eq $Identity) {
    throw 'API and IdentityServer must use distinct app names.'
}
if (-not $PSCmdlet.ShouldProcess("$ResourceGroup / $Plan", 'Create free development hosting')) {
    return
}

Invoke-Azure group create -n $ResourceGroup -l $Region -o none
$plans = Invoke-Azure appservice plan list -g $ResourceGroup -o json | ConvertFrom-Json
$existing = $plans | Where-Object name -eq $Plan
if ($existing) {
    if ($existing.sku.name -ne 'F1' -or -not $existing.reserved) {
        throw 'Existing plan is not Linux F1. Refusing to change it.'
    }
} else {
    Invoke-Azure appservice plan create -g $ResourceGroup -n $Plan -l $Region --is-linux --sku F1 -o none
}
$planId = Invoke-Azure appservice plan show -g $ResourceGroup -n $Plan --query id -o tsv
foreach ($name in @($Api, $Identity)) {
    $apps = Invoke-Azure webapp list -g $ResourceGroup -o json | ConvertFrom-Json
    $app = $apps | Where-Object name -eq $name
    if ($app) {
        if ($app.serverFarmId -ne $planId) {
            throw "Existing app $name is not on the approved free plan."
        }
    } else {
        Invoke-Azure webapp create -g $ResourceGroup -p $Plan -n $name --runtime 'DOTNETCORE:10.0' -o none
    }
    Invoke-Azure webapp update -g $ResourceGroup -n $name --https-only true -o none
    Invoke-Azure webapp show -g $ResourceGroup -n $name --query '{Name:name,Host:defaultHostName}' -o table
}
