#Requires -Version 5.1
<# خروجی EXE مستقل و تک‌فایلی ایران‌دسک (Self-contained؛ کاربر نهایی به .NET نیاز ندارد)
   استفاده: powershell -ExecutionPolicy Bypass -File scripts\publish.ps1 [-Runtime win-arm64]
   خروجی:   installers\win-x64\IranDesk.exe   (یا win-arm64)
#>
param(
    [ValidateSet('win-x64', 'win-arm64')]
    [string]$Runtime = 'win-x64'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "installers\$Runtime"

Write-Host "== انتشار ($Runtime) =="
dotnet publish "$root\src\IranDesk.UI\IranDesk.UI.csproj" `
    -c Release -r $Runtime --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false `
    -o $out

Write-Host "== خروجی آماده است =="
Write-Host "$out\IranDesk.exe"
Write-Host "این فایل روی هر ویندوز ۱۰/۱۱ بدون نصب .NET اجرا می‌شود."
