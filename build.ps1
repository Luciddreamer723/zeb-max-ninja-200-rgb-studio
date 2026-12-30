$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
  throw "Built-in .NET Framework csc.exe not found at $csc"
}
$root = $PSScriptRoot
$out = Join-Path $root "ZebMaxNinjaRgbStudio.exe"
$src = Join-Path $root "Program.cs"
$ico = Join-Path $root "app.ico"
$html = Join-Path $root "ui\index.html"
$css  = Join-Path $root "ui\styles.css"
$js   = Join-Path $root "ui\app.js"

$argsList = @(
  "/nologo",
  "/optimize+",
  "/target:winexe",
  "/out:$out",
  "/r:System.dll",
  "/r:System.Drawing.dll",
  "/r:System.Windows.Forms.dll",
  "/r:System.Web.Extensions.dll",
  "/resource:$html,ui.index.html",
  "/resource:$css,ui.styles.css",
  "/resource:$js,ui.app.js"
)
if (Test-Path $ico) {
  $argsList += "/win32icon:$ico"
}
$argsList += $src

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
  throw "csc.exe failed with exit code $LASTEXITCODE"
}
Write-Host "Built single-file portable app: $out ($((Get-Item $out).Length) bytes)"
