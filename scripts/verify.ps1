# Verifies a clean build on this machine and writes build-logs\verify.log
# Usage:  powershell -ExecutionPolicy Bypass -File scripts\verify.ps1 [-Docker]
param([switch]$Docker)

$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
New-Item -ItemType Directory -Force build-logs | Out-Null
$log = Join-Path $root 'build-logs\verify.log'
"verify run $(Get-Date -Format s)" | Set-Content -Encoding utf8 $log
$summary = @()

function Invoke-Step($name, $command, $directory = '.') {
    Write-Host "== $name"
    Add-Content -Encoding utf8 $log "`r`n===== $name : $command"
    Push-Location (Join-Path $root $directory)
    $output = cmd /c "$command 2>&1"
    $code = $LASTEXITCODE
    Pop-Location
    $output | Add-Content -Encoding utf8 $log
    Add-Content -Encoding utf8 $log "----- exit code $code"
    $script:summary += "{0,-16} {1}" -f $name, $(if ($code -eq 0) { 'OK' } else { "FAILED ($code)" })
}

Invoke-Step 'git-log'        'git log --oneline'
Invoke-Step 'git-status'     'git status --short'
Invoke-Step 'dotnet-sdks'    'dotnet --list-sdks'
Invoke-Step 'node'           'node -v'
Invoke-Step 'dotnet-build'   'dotnet build FieldEventManagement.slnx'
Invoke-Step 'dotnet-test'    'dotnet test FieldEventManagement.slnx'
Invoke-Step 'npm-install'    'npm install --no-audit --no-fund' 'web'
Invoke-Step 'angular-build'  'npm run build' 'web'
Invoke-Step 'compose-config' 'docker compose --env-file .env.example config -q'
if ($Docker) {
    Invoke-Step 'docker-build' 'docker compose --env-file .env.example build'
}

$summary | ForEach-Object { Write-Host $_ }
Add-Content -Encoding utf8 $log "`r`n===== SUMMARY"
Add-Content -Encoding utf8 $log $summary
Write-Host "Full log: $log"
