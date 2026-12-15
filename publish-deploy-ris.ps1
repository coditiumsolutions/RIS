# Publish RIS to live_ris_<datetime>, inject Production settings, copy to server C:\Live,
# and point IIS site "ris" at the new folder.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$secretsPath = Join-Path $root "deploy.secrets.ps1"
if (-not (Test-Path $secretsPath)) {
    Write-Error "Missing deploy.secrets.ps1. Create it with DeployServer, DeployUser, DeployPassword, DeployLiveRoot, DeployIisSite."
}
. $secretsPath

$stamp = Get-Date -Format "yyyyMMdd_HHmmss"
$folderName = "live_ris_$stamp"
$localOut = Join-Path $root $folderName
$project = Join-Path $root "ResidentPortal.csproj"
$remoteDir = Join-Path $DeployLiveRoot $folderName
$zipLocal = Join-Path $root "$folderName.zip"
$zipRemote = Join-Path $DeployLiveRoot "$folderName.zip"

Write-Host "==> Publishing Release to $folderName"
dotnet publish $project -c Release -o $localOut
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$secretLine = dotnet user-secrets list --project $project |
    Where-Object { $_ -like "ConnectionStrings:DefaultConnection*" } |
    Select-Object -First 1
if (-not $secretLine) {
    Write-Error "ConnectionStrings:DefaultConnection missing from user-secrets."
}
$connectionString = ($secretLine -split "=", 2)[1].Trim()
if ([string]::IsNullOrWhiteSpace($connectionString)) {
    Write-Error "ConnectionStrings:DefaultConnection user-secret is empty."
}

$production = @{
    ConnectionStrings = @{ DefaultConnection = $connectionString }
    DataProtection    = @{ KeysPath = "App_Data/keys" }
    Seed              = @{ Enabled = $false }
} | ConvertTo-Json -Depth 5
Set-Content -Path (Join-Path $localOut "appsettings.Production.json") -Value $production -Encoding UTF8

New-Item -ItemType Directory -Force -Path (Join-Path $localOut "logs") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $localOut "App_Data\keys") | Out-Null

# Ensure Production env + stdout logging even if source web.config drifted
$webConfigPath = Join-Path $localOut "web.config"
if (Test-Path $webConfigPath) {
    [xml]$web = Get-Content $webConfigPath
    $asp = $web.configuration.location.'system.webServer'.aspNetCore
    if ($asp) {
        $asp.SetAttribute("stdoutLogEnabled", "true")
        $asp.SetAttribute("stdoutLogFile", ".\logs\stdout")
        $envNode = $asp.SelectSingleNode("environmentVariables")
        if (-not $envNode) {
            $envNode = $web.CreateElement("environmentVariables")
            [void]$asp.AppendChild($envNode)
        }
        $existing = $envNode.SelectSingleNode("environmentVariable[@name='ASPNETCORE_ENVIRONMENT']")
        if (-not $existing) {
            $ev = $web.CreateElement("environmentVariable")
            $ev.SetAttribute("name", "ASPNETCORE_ENVIRONMENT")
            $ev.SetAttribute("value", "Production")
            [void]$envNode.AppendChild($ev)
        } else {
            $existing.SetAttribute("value", "Production")
        }
        $web.Save($webConfigPath)
    }
}

Write-Host "==> Packing $folderName.zip"
if (Test-Path $zipLocal) { Remove-Item $zipLocal -Force }
Compress-Archive -Path (Join-Path $localOut "*") -DestinationPath $zipLocal -CompressionLevel Optimal

Write-Host "==> Connecting to $DeployServer"
$secure = ConvertTo-SecureString $DeployPassword -AsPlainText -Force
$cred = New-Object System.Management.Automation.PSCredential ($DeployUser, $secure)

Write-Host "==> Copying package to $remoteDir"
$session = New-PSSession -ComputerName $DeployServer -Credential $cred
try {
    Invoke-Command -Session $session -ScriptBlock {
        param($liveRoot)
        Import-Module WebAdministration -ErrorAction Stop
        if (-not (Test-Path $liveRoot)) {
            New-Item -ItemType Directory -Force -Path $liveRoot | Out-Null
        }
    } -ArgumentList $DeployLiveRoot

    Copy-Item -Path $zipLocal -Destination $zipRemote -ToSession $session -Force

    Invoke-Command -Session $session -ScriptBlock {
        param($liveRoot, $folderName, $zipRemote, $remoteDir, $siteName)

        Import-Module WebAdministration -ErrorAction Stop

        if (Test-Path $remoteDir) {
            Remove-Item $remoteDir -Recurse -Force
        }
        New-Item -ItemType Directory -Force -Path $remoteDir | Out-Null
        Expand-Archive -Path $zipRemote -DestinationPath $remoteDir -Force
        Remove-Item $zipRemote -Force

        New-Item -ItemType Directory -Force -Path (Join-Path $remoteDir "logs") | Out-Null
        New-Item -ItemType Directory -Force -Path (Join-Path $remoteDir "App_Data\keys") | Out-Null

        $site = Get-Website -Name $siteName -ErrorAction Stop
        $pool = $site.applicationPool
        Write-Host "Stopping app pool $pool"
        if ((Get-WebAppPoolState -Name $pool).Value -ne "Stopped") {
            Stop-WebAppPool -Name $pool
            $deadline = (Get-Date).AddSeconds(30)
            while ((Get-WebAppPoolState -Name $pool).Value -ne "Stopped" -and (Get-Date) -lt $deadline) {
                Start-Sleep -Milliseconds 500
            }
        }

        Write-Host "Setting IIS site '$siteName' physicalPath => $remoteDir"
        Set-ItemProperty "IIS:\Sites\$siteName" -Name physicalPath -Value $remoteDir

        # Keep a stable junction/copy alias for convenience
        $stable = Join-Path $liveRoot "live_ris"
        if (Test-Path $stable) {
            cmd /c "rmdir `"$stable`"" 2>$null | Out-Null
            if (Test-Path $stable) { Remove-Item $stable -Recurse -Force -ErrorAction SilentlyContinue }
        }
        cmd /c "mklink /J `"$stable`" `"$remoteDir`"" | Out-Null

        Write-Host "Starting app pool $pool"
        Start-WebAppPool -Name $pool

        $pathNow = (Get-Website -Name $siteName).physicalPath
        Write-Host "IIS '$siteName' now points to: $pathNow"
        Write-Host "Stable link: $stable"
    } -ArgumentList $DeployLiveRoot, $folderName, $zipRemote, $remoteDir, $DeployIisSite
}
finally {
    if ($session) { Remove-PSSession $session }
}

Remove-Item $zipLocal -Force -ErrorAction SilentlyContinue

Write-Host "==> Done. Deployed $folderName to ${DeployServer}:$remoteDir and updated IIS site '$DeployIisSite'."
Write-Host "Local publish folder kept at: $localOut"
