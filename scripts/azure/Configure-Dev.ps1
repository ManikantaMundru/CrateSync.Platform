[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$SubscriptionId,
    [Parameter(Mandatory)][string]$WebOrigin,
    [string]$ResourceGroup = 'rg-cratesync-dev',
    [string]$Api = 'cratesync-dev-api',
    [string]$Identity = 'cratesync-dev-identity'
)
$ErrorActionPreference = 'Stop'

function Invoke-Azure {
    # Keep this a simple function: advanced parameter binding intercepts
    # native Azure CLI flags such as -o, -g and -n in Windows PowerShell.
    $cliArguments = $args
    & az @cliArguments
    if ($LASTEXITCODE -ne 0) { throw 'Azure CLI operation failed.' }
}

if ((Invoke-Azure account show --query id -o tsv) -ne $SubscriptionId) {
    throw 'Select the approved subscription first.'
}
$uri = [Uri]$WebOrigin
if (-not $uri.IsAbsoluteUri -or $uri.Scheme -ne 'https' -or
    $WebOrigin -ne $uri.GetLeftPart([UriPartial]::Authority)) {
    throw 'WebOrigin must be an HTTPS origin without a path or trailing slash.'
}
$idHost = Invoke-Azure webapp show -g $ResourceGroup -n $Identity --query defaultHostName -o tsv
$apiHost = Invoke-Azure webapp show -g $ResourceGroup -n $Api --query defaultHostName -o tsv

if ($PSCmdlet.ShouldProcess($ResourceGroup, 'Configure non-secret dev environment variables')) {
    Invoke-Azure webapp config appsettings set -g $ResourceGroup -n $Api --settings 'ASPNETCORE_ENVIRONMENT=Staging' 'ASPNETCORE_FORWARDEDHEADERS_ENABLED=true' "AllowedHosts=$apiHost" "Identity__Authority=https://$idHost" 'Identity__Audience=cratesync.api' "Web__BaseUrl=$WebOrigin" 'DataProtection__UseSqlKeyRing=true' 'Reports__Email__Enabled=false' 'Reports__Scheduling__Enabled=false' 'Swagger__Enabled=false' -o none
    Invoke-Azure webapp config appsettings set -g $ResourceGroup -n $Identity --settings 'ASPNETCORE_ENVIRONMENT=Staging' 'ASPNETCORE_FORWARDEDHEADERS_ENABLED=true' "AllowedHosts=$idHost" "Clients__CrateSyncWeb__BaseUrl=$WebOrigin" 'DataProtection__UseSqlKeyRing=true' 'IdentityServer__UseConfiguredSigningCertificate=true' 'BootstrapSuperAdmin__Enabled=false' -o none
}
Write-Host "VITE_API_BASE_URL=https://$apiHost"
Write-Host "VITE_IDENTITY_AUTHORITY=https://$idHost"
Write-Host 'Add SQL and certificate secrets separately in App Service Environment variables before deploying.'
