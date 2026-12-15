
param(
    [ValidateSet("All", "Identity", "Api", "Web")]
    [string]$Target = "All",

    [switch]$SkipGitPull
)

$ErrorActionPreference = "Continue"

# ============================================================
# Configuration
# ============================================================

$repoRoot = "C:\Users\manik\source\repos\CrateSync.Platform"

$subscriptionId = "8a9428e7-7245-4eec-97c4-cb247896eb03"
$resourceGroup = "rg-cratesync-dev"

$identityApp = "cratesync-dev-identity"
$apiApp = "cratesync-dev-api"
$webApp = "cratesync-dev-web"

$identityUrl = "https://cratesync-dev-identity.azurewebsites.net"
$apiUrl = "https://cratesync-dev-api.azurewebsites.net"
$webUrl = "https://icy-bay-0d5ead90f.5.azurestaticapps.net"

$identityProject = Join-Path $repoRoot "src\Host\CrateSync.Platform.IdentityServer"
$apiProject = Join-Path $repoRoot "src\Host\CrateSync.Platform.Api"
$webProject = Join-Path $repoRoot "src\Web\cratesync-web"

$publishRoot = Join-Path $env:LOCALAPPDATA "CrateSync\Publish"

$startTime = Get-Date

# ============================================================
# Helper functions
# ============================================================

function Write-Step {
    param([string]$Message)

    Write-Host ""
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host $Message -ForegroundColor Cyan
    Write-Host "============================================================" -ForegroundColor Cyan
}

function Assert-ExitCode {
    param(
        [int]$ExitCode,
        [string]$Message
    )

    if ($ExitCode -ne 0) {
        throw "$Message (Exit code: $ExitCode)"
    }
}

function Assert-Command {
    param([string]$Command)

    if (-not (Get-Command $Command -ErrorAction SilentlyContinue)) {
        throw "Required command not found: $Command"
    }
}

function Test-ApplicationHealth {
    param(
        [string]$Name,
        [string]$Url,
        [int]$MaxAttempts = 12
    )

    Write-Host "Checking $Name health..." -ForegroundColor Yellow

    for ($attempt = 1; $attempt -le $MaxAttempts; $attempt++) {

        try {
            $response = Invoke-WebRequest `
                -Uri $Url `
                -UseBasicParsing `
                -TimeoutSec 30 `
                -ErrorAction Stop

            if ($response.StatusCode -eq 200) {
                Write-Host "$Name is responding successfully." -ForegroundColor Green
                Write-Host $response.Content
                return
            }
        }
        catch {
            Write-Host "Attempt $attempt of $MaxAttempts failed." -ForegroundColor Yellow
        }

        if ($attempt -lt $MaxAttempts) {
            Start-Sleep -Seconds 10
        }
    }

    throw "$Name did not pass the health check. URL: $Url"
}

function New-DeploymentZip {
    param(
        [string]$SourceDirectory,
        [string]$ZipPath
    )

    if (-not (Test-Path $SourceDirectory)) {
        throw "Publish directory not found: $SourceDirectory"
    }

    if (Test-Path $ZipPath) {
        Remove-Item $ZipPath -Force -ErrorAction Stop
    }

    # Use tar.exe instead of Compress-Archive.
    # This avoids Windows path separators inside Linux deployment ZIPs.

    tar.exe -a -cf $ZipPath -C $SourceDirectory .

    Assert-ExitCode $LASTEXITCODE "ZIP creation failed"

    # Validate the ZIP archive

    Add-Type -AssemblyName System.IO.Compression.FileSystem

    $zip = [System.IO.Compression.ZipFile]::OpenRead($ZipPath)

    try {
        if ($zip.Entries.Count -eq 0) {
            throw "Deployment ZIP is empty."
        }

        $invalidEntries = @(
            $zip.Entries | Where-Object {
                $_.FullName.Contains('\')
            }
        )

        if ($invalidEntries.Count -gt 0) {
            throw "ZIP contains invalid Windows-style paths."
        }
    }
    finally {
        $zip.Dispose()
    }

    $sizeMB = [math]::Round(
        (Get-Item $ZipPath).Length / 1MB,
        2
    )

    Write-Host "ZIP validated: $ZipPath ($sizeMB MB)" -ForegroundColor Green
}

function Publish-Backend {
    param(
        [string]$Name,
        [string]$ProjectPath,
        [string]$AppName,
        [string]$HealthUrl,
        [string]$ReadinessUrl
    )

    Write-Step "Publishing $Name"

    $outputDirectory = Join-Path $publishRoot $Name
    $zipPath = Join-Path $publishRoot "$Name.zip"

    # Prevent accidental production deployments

    if ($AppName -notin @(
        "cratesync-dev-identity",
        "cratesync-dev-api"
    )) {
        throw "Deployment to this App Service is not permitted."
    }

    # Remove previous local publish output

    if (Test-Path $outputDirectory) {
        Remove-Item $outputDirectory `
            -Recurse -Force -ErrorAction Stop
    }

    New-Item `
        -ItemType Directory `
        -Path $outputDirectory `
        -Force `
        -ErrorAction Stop | Out-Null

    # Build and publish

    dotnet publish $ProjectPath `
        -c Release `
        -o $outputDirectory

    Assert-ExitCode $LASTEXITCODE "$Name publish failed"

    # Create and validate Linux-compatible ZIP

    New-DeploymentZip `
        -SourceDirectory $outputDirectory `
        -ZipPath $zipPath

    # Deploy to Azure

    Write-Step "Deploying $Name to Azure"

    az webapp deploy `
        --subscription $subscriptionId `
        --resource-group $resourceGroup `
        --name $AppName `
        --src-path $zipPath `
        --type zip `
        --clean true

    Assert-ExitCode $LASTEXITCODE "$Name Azure deployment failed"

    # Verify application startup and SQL connectivity

    Test-ApplicationHealth `
        -Name $Name `
        -Url $HealthUrl

    Test-ApplicationHealth `
        -Name "$Name database readiness" `
        -Url $ReadinessUrl

    Write-Host "$Name deployment completed." -ForegroundColor Green
}

# ============================================================
# Main deployment
# ============================================================

try {

    Write-Step "CrateSync DEV - Local Azure Deployment"

    Write-Host "Deployment target: $Target"
    Write-Host "Resource group:    $resourceGroup"
    Write-Host "Environment:       Development"

    # --------------------------------------------------------
    # 1. Prerequisites
    # --------------------------------------------------------

    Write-Step "Checking prerequisites"

    Assert-Command "az"
    Assert-Command "git"

    if ($Target -in @("All", "Identity", "Api")) {
        Assert-Command "dotnet"
        Assert-Command "tar.exe"
    }

    if ($Target -in @("All", "Web")) {
        Assert-Command "node"
        Assert-Command "npm.cmd"
        Assert-Command "npx.cmd"
    }

    if (-not (Test-Path $repoRoot)) {
        throw "Repository directory not found."
    }

    Set-Location $repoRoot

    New-Item `
        -ItemType Directory `
        -Path $publishRoot `
        -Force `
        -ErrorAction Stop | Out-Null

    # --------------------------------------------------------
    # 2. Verify Azure authentication
    # --------------------------------------------------------

    Write-Step "Verifying Azure subscription"

    az account show --output none

    Assert-ExitCode $LASTEXITCODE `
        "Azure login required. Run az login first"

    az account set --subscription $subscriptionId

    Assert-ExitCode $LASTEXITCODE `
        "Unable to select Azure subscription"

    $currentSubscription = az account show `
        --query id `
        -o tsv

    Assert-ExitCode $LASTEXITCODE `
        "Unable to verify subscription"

    if ($currentSubscription -ne $subscriptionId) {
        throw "Incorrect Azure subscription selected."
    }

    az account show `
        --query "{Subscription:name, State:state}" `
        -o table

    # --------------------------------------------------------
    # 3. Verify Git branch and update source
    # --------------------------------------------------------

    Write-Step "Checking source code"

    $currentBranch = git branch --show-current

    Assert-ExitCode $LASTEXITCODE `
        "Unable to determine Git branch"

    if ($currentBranch -ne "develop") {
        throw "Switch to develop before deployment. Current branch: $currentBranch"
    }

    $workingChanges = @(git status --porcelain)

    Assert-ExitCode $LASTEXITCODE `
        "Unable to inspect Git working tree"

    if ($workingChanges.Count -gt 0) {
        throw "Uncommitted changes detected. Commit or stash them before deployment."
    }

    if (-not $SkipGitPull) {

        git pull --ff-only origin develop

        Assert-ExitCode $LASTEXITCODE "Git pull failed"
    }

    $commit = git rev-parse --short HEAD

    Assert-ExitCode $LASTEXITCODE `
        "Unable to determine commit"

    Write-Host "Deploying branch: develop"
    Write-Host "Deploying commit: $commit"

    # --------------------------------------------------------
    # 4. Deploy IdentityServer
    # --------------------------------------------------------

    if ($Target -in @("All", "Identity")) {

        Publish-Backend `
            -Name "identity" `
            -ProjectPath $identityProject `
            -AppName $identityApp `
            -HealthUrl "$identityUrl/health" `
            -ReadinessUrl "$identityUrl/health/ready"

        # Validate OpenID Connect discovery

        Write-Step "Verifying OpenID Connect discovery"

        $discovery = Invoke-RestMethod `
            -Uri "$identityUrl/.well-known/openid-configuration" `
            -TimeoutSec 60 `
            -ErrorAction Stop

        if ($discovery.issuer -ne $identityUrl) {
            throw "IdentityServer issuer does not match the configured URL."
        }

        Write-Host "Issuer: $($discovery.issuer)" -ForegroundColor Green
    }

    # --------------------------------------------------------
    # 5. Deploy Backend API
    # --------------------------------------------------------

    if ($Target -in @("All", "Api")) {

        Publish-Backend `
            -Name "api" `
            -ProjectPath $apiProject `
            -AppName $apiApp `
            -HealthUrl "$apiUrl/health" `
            -ReadinessUrl "$apiUrl/health/ready"
    }

    # --------------------------------------------------------
    # 6. Build and deploy Vue frontend
    # --------------------------------------------------------

    if ($Target -in @("All", "Web")) {

        Write-Step "Building Vue frontend"

        Set-Location $webProject

        $previousApiUrl = $env:VITE_API_BASE_URL
        $previousIdentityUrl = $env:VITE_IDENTITY_AUTHORITY
        $previousToken = $env:SWA_CLI_DEPLOYMENT_TOKEN

        try {

            $env:VITE_API_BASE_URL = $apiUrl
            $env:VITE_IDENTITY_AUTHORITY = $identityUrl

            # Install dependencies

            npm.cmd install

            Assert-ExitCode $LASTEXITCODE "npm install failed"

            # Remove old frontend output

            if (Test-Path ".\dist") {
                Remove-Item ".\dist" `
                    -Recurse -Force -ErrorAction Stop
            }

            # Build frontend

            npm.cmd run build

            Assert-ExitCode $LASTEXITCODE "Frontend build failed"

            if (-not (Test-Path ".\dist\index.html")) {
                throw "Frontend build output is missing."
            }

            # Verify the known development deployment target

            if ($webApp -ne "cratesync-dev-web") {
                throw "Static Web App deployment target is not permitted."
            }

            # Retrieve deployment token securely

            Write-Step "Retrieving Static Web App deployment token"

            $token = az staticwebapp secrets list `
                --subscription $subscriptionId `
                --name $webApp `
                --resource-group $resourceGroup `
                --query "properties.apiKey" `
                -o tsv

            Assert-ExitCode $LASTEXITCODE `
                "Unable to retrieve deployment token"

            if ([string]::IsNullOrWhiteSpace($token)) {
                throw "Static Web App deployment token is empty."
            }

            $env:SWA_CLI_DEPLOYMENT_TOKEN = $token.Trim()
            $token = $null

            # Deploy to existing development Static Web App.
            # 'production' means its primary hosting environment.

            Write-Step "Deploying Vue frontend"

            npx.cmd --yes `
                @azure/static-web-apps-cli@2.1.0 `
                deploy ./dist `
                --env production

            Assert-ExitCode $LASTEXITCODE `
                "Static Web App deployment failed"

            Test-ApplicationHealth `
                -Name "Vue frontend" `
                -Url $webUrl
        }
        finally {

            # Remove deployment token and restore previous settings

            $token = $null
            $env:SWA_CLI_DEPLOYMENT_TOKEN = $previousToken
            $env:VITE_API_BASE_URL = $previousApiUrl
            $env:VITE_IDENTITY_AUTHORITY = $previousIdentityUrl
        }
    }

    # --------------------------------------------------------
    # 7. Deployment summary
    # --------------------------------------------------------

    $duration = (Get-Date) - $startTime

    Write-Step "DEPLOYMENT COMPLETED SUCCESSFULLY"

    Write-Host "Target:   $Target" -ForegroundColor Green
    Write-Host "Commit:   $commit" -ForegroundColor Green
    Write-Host "Duration: $($duration.ToString('hh\:mm\:ss'))"

    Write-Host ""
    Write-Host "CrateSync frontend:"
    Write-Host $webUrl -ForegroundColor Green

    Write-Host ""
    Write-Host "Backend API:"
    Write-Host "$apiUrl/health"

    Write-Host ""
    Write-Host "IdentityServer:"
    Write-Host "$identityUrl/health"

}
catch {

    Write-Host ""
    Write-Host "============================================================" -ForegroundColor Red
    Write-Host "DEPLOYMENT FAILED" -ForegroundColor Red
    Write-Host "============================================================" -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor Red

    throw
}
finally {

    Set-Location $repoRoot
}
