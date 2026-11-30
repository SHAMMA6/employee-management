#Requires -Version 5.1
<#
.SYNOPSIS
  Exports every Mermaid diagram in documentation/diagrams (*.mmd) to SVG and PNG.
.DESCRIPTION
  The exports let reviewers read the diagrams without a Mermaid renderer (e.g. inside the submission zip). Uses
  @mermaid-js/mermaid-cli (MIT) through npx. When Google Chrome is installed it is reused, so Puppeteer does not
  download a browser.
.PARAMETER ChromePath
  Chrome/Chromium executable to use. Defaults to the standard Google Chrome install location when present.
.EXAMPLE
  ./scripts/export-diagrams.ps1
#>
[CmdletBinding()]
param([string]$ChromePath = "$env:ProgramFiles\Google\Chrome\Application\chrome.exe")

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $repoRoot 'documentation/diagrams'
$mmdcVersion = '11.17.1'
$config = New-TemporaryFile

try {
    if ($ChromePath -and (Test-Path $ChromePath)) {
        $settings = @{ executablePath = $ChromePath; args = @('--no-sandbox') }
        $env:PUPPETEER_SKIP_DOWNLOAD = '1'
    }
    else {
        $settings = @{ args = @('--no-sandbox') }
    }
    $settings | ConvertTo-Json | Set-Content -Path $config -Encoding ascii

    foreach ($source in Get-ChildItem -Path $dir -Filter '*.mmd') {
        $name = $source.BaseName
        Write-Host "Exporting $name"
        & npx -y "@mermaid-js/mermaid-cli@$mmdcVersion" -p $config -i $source.FullName -o (Join-Path $dir "$name.svg") -b white -q
        if ($LASTEXITCODE -ne 0) { throw "SVG export failed for $name" }
        & npx -y "@mermaid-js/mermaid-cli@$mmdcVersion" -p $config -i $source.FullName -o (Join-Path $dir "$name.png") -b white -s 2 -q
        if ($LASTEXITCODE -ne 0) { throw "PNG export failed for $name" }
    }
    Write-Host "Done: $dir" -ForegroundColor Green
}
finally {
    Remove-Item $config -ErrorAction SilentlyContinue
}
