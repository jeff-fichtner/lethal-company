# Runs every check: the tests on made-up saves, then those on this machine's own saves, which are only read.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\..\read-env.ps1')
Get-Setting 'LC_SAVES' | Out-Null
Set-Location $PSScriptRoot
dotnet test --solution SaveTools.slnx
exit $LASTEXITCODE
