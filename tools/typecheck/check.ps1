#requires -Version 7
<#
.SYNOPSIS
    Type-checks the browser scripts that opt in with // @ts-check, using the TypeScript pinned in package-lock.json.
.DESCRIPTION
    Runs `npm ci` (exact, locked versions) and then `tsc --noEmit -p .`. Nothing is compiled or written: the scripts stay
    plain JavaScript and ship as they are. Exits non-zero when tsc reports an error.

    Needs only `node` on PATH. The CI image (huddle-ci) has Node from Ubuntu's package, which carries no npm, so when npm
    is missing it is fetched through corepack (which that package does carry). tsc is started through node rather than
    npx for the same reason.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $env:COREPACK_ENABLE_DOWNLOAD_PROMPT = '0'
    if (Get-Command npm -ErrorAction SilentlyContinue) {
        npm ci --no-audit --no-fund --loglevel=error
    }
    else {
        corepack npm@11 ci --no-audit --no-fund --loglevel=error
    }
    if ($LASTEXITCODE -ne 0) { throw "npm ci failed ($LASTEXITCODE)." }

    node node_modules/typescript/bin/tsc -p . --pretty false
    if ($LASTEXITCODE -eq 0) { Write-Host 'TYPECHECK ok' }
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
