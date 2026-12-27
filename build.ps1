$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$src = Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object { $_.FullName }
$icon = Join-Path $PSScriptRoot "assets\icon.ico"

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/out:$PSScriptRoot\OpenBattery.exe",
    "/r:System.Windows.Forms.dll",
    "/r:System.Drawing.dll",
    "/r:System.Web.Extensions.dll"
)
if (Test-Path $icon) {
    $argsList += "/win32icon:$icon"
}
$argsList += $src

& $csc @argsList
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Build OK: $PSScriptRoot\OpenBattery.exe"
