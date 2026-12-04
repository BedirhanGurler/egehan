<#
  Checks that a built VSIX carries everything the extension needs at run time.

  A VSIX is a zip, and the packer only includes what the project tells it to. A missing engine
  assembly or a missing WebView2 loader does not fail the build — it fails on somebody's machine,
  the first time they open the timeline. So the build asks.
#>
param([Parameter(Mandatory = $true)][string]$Path)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

if (-not (Test-Path $Path)) { throw "No VSIX at $Path" }

$zip = [System.IO.Compression.ZipFile]::OpenRead($Path)
try {
    $entries = $zip.Entries | ForEach-Object { $_.FullName.Replace('\', '/') }
} finally {
    $zip.Dispose()
}

$required = @(
    'extension.vsixmanifest',
    'Egehan.VisualStudio.dll',
    'Egehan.VisualStudio.pkgdef',
    'Egehan.Core.dll',
    'Microsoft.Web.WebView2.Core.dll',
    'Microsoft.Web.WebView2.Wpf.dll',
    'runtimes/win-x64/native/WebView2Loader.dll',
    'runtimes/win-arm64/native/WebView2Loader.dll',
    'Resources/icon.png',
    'Resources/LICENSE.txt'
)

# System.Text.Json is deliberately not on the list. Visual Studio ships it and redirects every
# extension to its own copy, so the VSSDK packer leaves it out of the VSIX on purpose.

$missing = $required | Where-Object { $entries -notcontains $_ }

Write-Host "$(Split-Path $Path -Leaf): $($entries.Count) files"
$entries | Sort-Object | ForEach-Object { Write-Host "  $_" }

if ($missing.Count -gt 0) {
    $missing | ForEach-Object { Write-Host "::error::The VSIX is missing $_" }
    throw "The VSIX is missing $($missing.Count) required file(s)."
}

Write-Host "The VSIX carries everything it needs."
