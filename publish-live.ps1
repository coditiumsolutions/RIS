# Publishes Release to .\live_ris and injects Production connection settings
# from local user-secrets so IIS does not start with an empty DefaultConnection.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root "ResidentPortal.csproj"
$outDir = Join-Path $root "live_ris"

Write-Host "Publishing to $outDir ..."
dotnet publish $project -c Release -o $outDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$secretLine = dotnet user-secrets list --project $project |
    Where-Object { $_ -like "ConnectionStrings:DefaultConnection*" } |
    Select-Object -First 1
if (-not $secretLine) {
    Write-Error "ConnectionStrings:DefaultConnection is missing from user-secrets. Set it before publishing."
}
$connectionString = ($secretLine -split "=", 2)[1].Trim()
if ([string]::IsNullOrWhiteSpace($connectionString)) {
    Write-Error "ConnectionStrings:DefaultConnection user-secret is empty."
}

$productionPath = Join-Path $outDir "appsettings.Production.json"
$production = @{
    ConnectionStrings = @{
        DefaultConnection = $connectionString
    }
    DataProtection = @{
        KeysPath = "App_Data/keys"
    }
    Seed = @{
        Enabled = $false
    }
} | ConvertTo-Json -Depth 5
Set-Content -Path $productionPath -Value $production -Encoding UTF8

New-Item -ItemType Directory -Force -Path (Join-Path $outDir "logs") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $outDir "App_Data\keys") | Out-Null

Write-Host "Done. live_ris includes appsettings.Production.json (connection string from user-secrets)."
Write-Host "Copy the full live_ris folder to the IIS site root for ris.coditium.com."
