#Requires -Version 5.1
<# ساختن کل راه‌حل ایران‌دسک
   استفاده: powershell -ExecutionPolicy Bypass -File scripts\build.ps1 [-Configuration Debug]
#>
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

Write-Host "== بازیابی پکیج‌ها =="
dotnet restore "$root\IranDesk.sln"

Write-Host "== بیلد ($Configuration) =="
dotnet build "$root\IranDesk.sln" -c $Configuration --no-restore

Write-Host "== بیلد موفق =="
Write-Host "برای اجرا:      dotnet run --project src\IranDesk.UI"
Write-Host "برای تست‌ها:    dotnet test tests\IranDesk.Tests"
Write-Host "برای خروجی EXE: scripts\publish.ps1"
