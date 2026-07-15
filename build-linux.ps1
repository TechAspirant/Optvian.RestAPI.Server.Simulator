# Build a self-contained single-file Ubuntu (linux-x64) executable from Windows.
# Output: publish\linux-x64\optvian-simulator
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if (Test-Path publish\linux-x64) { Remove-Item -Recurse -Force publish\linux-x64 }
dotnet publish -c Release -r linux-x64 -o publish\linux-x64

Write-Host ""
Write-Host "Built: publish\linux-x64\optvian-simulator"
Write-Host "Copy that single file to Ubuntu, then: chmod +x optvian-simulator && ./optvian-simulator --port 8080"
