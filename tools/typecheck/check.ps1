#requires -Version 7
<#
.SYNOPSIS
    Type-checks the browser scripts that opt in with // @ts-check, using the TypeScript pinned in package-lock.json.
.DESCRIPTION
    Runs `npm ci` (exact, locked versions) and then `tsc --noEmit -p .`. Nothing is compiled or written: the scripts stay
    plain JavaScript and ship as they are. Exits non-zero when tsc reports an error.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    npm ci --no-audit --no-fund --loglevel=error
    if ($LASTEXITCODE -ne 0) { throw "npm ci failed ($LASTEXITCODE)." }

    npx --no-install tsc -p . --pretty false
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
