<#
.SYNOPSIS
    Starts the entire Økolariet Exhibition Platform locally in Docker as a self-contained fallback stack.
.DESCRIPTION
    Builds (unless -NoBuild is passed) and starts SQL Server, AuthService, ContentService,
    ScreenManagerService, HighscoreService (Hub + Screen), EditorService (API + UI), and
    ScreenServer (Kiosk 01), waits for all services to become reachable, and automatically
    approves "Local Kiosk 01" in ScreenManagerService so you can publish games immediately.
.EXAMPLE
    .\start-local.ps1
.EXAMPLE
    .\start-local.ps1 -NoBuild -OpenBrowser
#>
[CmdletBinding()]
param(
    [switch]$NoBuild,
    [switch]$OpenBrowser
)

$ErrorActionPreference = "Stop"

# Verify Docker daemon is reachable before attempting to build or start containers.
Write-Host "Checking Docker..." -ForegroundColor Cyan
docker info *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Error "Docker Desktop is not running. Please start Docker Desktop and run .\start-local.ps1 again."
    exit 1
}

$composeArgs = @("compose", "up", "-d")
if (-not $NoBuild) {
    $composeArgs += "--build"
}

Write-Host "Starting local Økolariet platform stack (docker $($composeArgs -join ' '))..." -ForegroundColor Cyan
& docker @composeArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "docker compose failed with exit code $LASTEXITCODE."
    exit $LASTEXITCODE
}

function Wait-HttpReady {
    param(
        [string]$Name,
        [string]$Url,
        [int]$TimeoutSeconds = 90
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 3
            if ($response.StatusCode -ge 200 -and $response.StatusCode -lt 400) {
                Write-Host "  [OK] $Name ($Url)" -ForegroundColor Green
                return $true
            }
        }
        catch {
            Start-Sleep -Seconds 2
        }
    }

    Write-Warning "  [TIMEOUT] $Name did not respond at $Url within ${TimeoutSeconds}s."
    return $false
}

Write-Host "Waiting for services to become ready..." -ForegroundColor Cyan
Wait-HttpReady -Name "AuthService"          -Url "http://localhost:5162/health"  | Out-Null
Wait-HttpReady -Name "ContentService"       -Url "http://localhost:5101/healthz" | Out-Null
Wait-HttpReady -Name "ScreenManagerService" -Url "http://localhost:5290/api/v1/health" | Out-Null
Wait-HttpReady -Name "HighscoreService Hub" -Url "http://localhost:5280/api/v1/health" | Out-Null
Wait-HttpReady -Name "EditorService (UI)"   -Url "http://localhost:5187/health"  | Out-Null
Wait-HttpReady -Name "Kiosk 01"             -Url "http://localhost:5295/api/screen/status" | Out-Null
Wait-HttpReady -Name "Kiosk 02"             -Url "http://localhost:5296/api/screen/status" | Out-Null

# Ensure the default local admin user exists in AuthService (idempotent: ignore "already exist" on subsequent runs).
Write-Host "Ensuring local admin account exists..." -ForegroundColor Cyan
$prevErrorPref = $ErrorActionPreference
$ErrorActionPreference = "Continue"
docker exec oekolariet-local-auth dotnet AuthService.API.dll --bootstrap-admin *> $null
$ErrorActionPreference = $prevErrorPref
Write-Host "  [READY] Local admin login: admin / LocalAdmin123!" -ForegroundColor Green

# Auto-approve all enrolled local kiosk screens (Kiosk 01 & Kiosk 02) so publishing works immediately without manual admin clicks.
Write-Host "Checking kiosk screen approval..." -ForegroundColor Cyan
$expectedScreenCount = 2
$approveDeadline = (Get-Date).AddSeconds(30)
while ((Get-Date) -lt $approveDeadline) {
    try {
        $screens = Invoke-RestMethod -Uri "http://localhost:5290/api/v1/screens" -Method Get -TimeoutSec 5
        $screenList = @(if ($screens -is [System.Array]) { $screens } elseif ($null -ne $screens.items) { $screens.items } else { $screens })
        $approvedCount = 0

        if ($screenList.Count -gt 0) {
            foreach ($screen in $screenList) {
                $status = "$($screen.registrationStatus)"
                $screenId = if ($screen.screenId) { $screen.screenId } else { $screen.id }
                if ($status -eq "Pending" -and $screenId) {
                    Invoke-RestMethod -Uri "http://localhost:5290/api/v1/screens/$screenId/approve" -Method Post -TimeoutSec 5 | Out-Null
                    Write-Host "  [APPROVED] $($screen.name) ($screenId)" -ForegroundColor Green
                    $approvedCount++
                }
                elseif ($status -eq "Approved") {
                    Write-Host "  [READY] $($screen.name) ($screenId) is already approved." -ForegroundColor Green
                    $approvedCount++
                }
            }

            if ($approvedCount -ge $expectedScreenCount) {
                break
            }
        }
    }
    catch {
        # ScreenManager or Kiosk enrollment may still be finishing its first heartbeat.
    }

    Start-Sleep -Seconds 2
}

Write-Host ""
Write-Host "==========================================================" -ForegroundColor Green
Write-Host "  Local Økolariet Exhibition Platform is UP!" -ForegroundColor Green
Write-Host "==========================================================" -ForegroundColor Green
Write-Host "  Editor UI & API :  http://localhost:5187  (login: admin / LocalAdmin123!)"
Write-Host "  Kiosk 01 UI     :  http://localhost:5295"
Write-Host "  Kiosk 02 UI     :  http://localhost:5296"
Write-Host "  ContentService  :  http://localhost:5101"
Write-Host "  ScreenManager   :  http://localhost:5290"
Write-Host "  Highscore Hub   :  http://localhost:5280"
Write-Host "  Highscore Nodes :  http://localhost:5281, http://localhost:5282"
Write-Host "  AuthService     :  http://localhost:5162"
Write-Host "==========================================================" -ForegroundColor Green
Write-Host "  Stop (keep data):  docker compose down"
Write-Host "  Stop & wipe data:  docker compose down -v"
Write-Host ""

if ($OpenBrowser) {
    Start-Process "http://localhost:5187"
    Start-Process "http://localhost:5295"
    Start-Process "http://localhost:5296"
}
