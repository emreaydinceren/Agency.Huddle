[Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseDeclaredVarsMoreThanAssignments', '', Justification = 'False positive: Pester sets variables in BeforeAll and reads them in It blocks, which the analyzer cannot see across scopes.')]
param()

BeforeDiscovery {
    $script:Ps51Path = Join-Path ([string]$env:SystemRoot) 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $script:NoPs51 = -not (Test-Path -LiteralPath $script:Ps51Path)
}

BeforeAll {
    $env:HUDDLE_INSTALL_NO_MAIN = '1'
    $ScriptPath = (Resolve-Path (Join-Path $PSScriptRoot '..\install.ps1')).Path
    . $ScriptPath
    Set-StrictMode -Version Latest
    $Ps51Path = Join-Path ([string]$env:SystemRoot) 'System32\WindowsPowerShell\v1.0\powershell.exe'

    # Runs a script block and returns everything it wrote to the host (information stream) as strings.
    function Get-HostLines {
        param([scriptblock]$Block)
        $lines = @(& $Block 6>&1 | ForEach-Object { [string]$_ })
        return , $lines
    }
}

Describe 'install.ps1 file shape' {
    It 'parses with Windows PowerShell 5.1' -Skip:$script:NoPs51 {
        $quoted = $ScriptPath.Replace("'", "''")
        $command = "`$t = `$null; `$e = `$null; [void][System.Management.Automation.Language.Parser]::ParseFile('$quoted', [ref]`$t, [ref]`$e); `$e | ForEach-Object { 'line ' + `$_.Extent.StartLineNumber + ': ' + `$_.Message }"
        $result = & $Ps51Path -NoProfile -Command $command
        $result | Should -BeNullOrEmpty
    }

    It 'is pure ASCII' {
        $bytes = [System.IO.File]::ReadAllBytes($ScriptPath)
        $bad = @($bytes | Where-Object { $_ -gt 127 })
        $bad.Count | Should -Be 0
    }

    It 'importing with HUDDLE_INSTALL_NO_MAIN set prints nothing and creates no files' {
        $savedLocal = $env:LOCALAPPDATA
        $probe = Join-Path ([System.IO.Path]::GetTempPath()) ('huddle-import-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $probe | Out-Null
        try {
            $env:LOCALAPPDATA = $probe
            $output = @(& { . $ScriptPath } *>&1)
            $output.Count | Should -Be 0
            @(Get-ChildItem -LiteralPath $probe -Force).Count | Should -Be 0
        }
        finally {
            $env:LOCALAPPDATA = $savedLocal
            Remove-Item -LiteralPath $probe -Recurse -Force
        }
    }
}

Describe 'Resolve-InstallPaths' {
    It 'uses the per-user LOCALAPPDATA defaults' {
        Mock Get-HostArchitecture { 'AMD64' }
        $paths = Resolve-InstallPaths
        $paths.InstallRoot | Should -Be (Join-Path $env:LOCALAPPDATA 'Programs\Agency.Huddle')
        $paths.DataRoot | Should -Be (Join-Path $env:LOCALAPPDATA 'Agency.Huddle')
        $paths.Rid | Should -Be 'win-x64'
    }

    It 'chooses the native win-arm64 release on an ARM64 PC' {
        Mock Get-HostArchitecture { 'ARM64' }
        (Resolve-InstallPaths).Rid | Should -Be 'win-arm64'
    }

    It 'derives the files under InstallRoot' {
        $paths = Resolve-InstallPaths
        $paths.ExePath | Should -BeLike '*app\Huddle.App.exe'
        $paths.NodeExe | Should -BeLike '*node\node.exe'
        $paths.AdapterEntry | Should -BeLike '*tools\acp\node_modules\@agentclientprotocol\claude-agent-acp\dist\index.js'
        $paths.StatePath | Should -BeLike '*install-state.json'
        $paths.LauncherPath | Should -BeLike '*huddle.cmd'
        $paths.ExePath | Should -BeLike ($paths.InstallRoot + '*')
        $paths.StatePath | Should -BeLike ($paths.InstallRoot + '*')
    }

    It 'puts the cache under DataRoot' {
        $paths = Resolve-InstallPaths
        $paths.CacheDir | Should -Be (Join-Path $paths.DataRoot 'cache')
    }

    It 'honours the InstallRoot and DataRoot overrides' {
        $paths = Resolve-InstallPaths -InstallRoot 'C:\x\inst' -DataRoot 'C:\x\data'
        $paths.InstallRoot | Should -Be 'C:\x\inst'
        $paths.DataRoot | Should -Be 'C:\x\data'
        $paths.ExePath | Should -Be 'C:\x\inst\app\Huddle.App.exe'
        $paths.CacheDir | Should -Be 'C:\x\data\cache'
    }

    It 'makes relative roots absolute against the session location' {
        $here = (Get-Location).ProviderPath
        $paths = Resolve-InstallPaths -InstallRoot '.\h' -DataRoot '.\d'
        $paths.InstallRoot | Should -Be (Join-Path $here 'h')
        $paths.DataRoot | Should -Be (Join-Path $here 'd')
        $paths.ExePath | Should -Be (Join-Path $here 'h\app\Huddle.App.exe')
        [System.IO.Path]::IsPathRooted($paths.CacheDir) | Should -BeTrue
    }

    It 'refuses a root on a drive that does not exist, with a fix' {
        { Resolve-InstallPaths -InstallRoot 'Q:\nodrive\x' } | Should -Throw '*fix:*'
        { Resolve-InstallPaths -DataRoot 'Q:\nodrive\x' } | Should -Throw '*fix:*'
    }

    It 'refuses a root that is not a file system path' {
        { Resolve-InstallPaths -InstallRoot 'HKCU:\Software\x' } | Should -Throw '*fix:*'
    }
}

Describe 'Resolve-AssetSource' {
    It 'resolves an existing folder BaseUrl to a file source' {
        $source = Resolve-AssetSource -Name 'x.zip' -BaseUrl $TestDrive -Version 'latest' -Repo 'o/r'
        $source.Kind | Should -Be 'file'
        $source.Location | Should -Be (Join-Path $TestDrive 'x.zip')
    }

    It 'resolves an https BaseUrl to a url source' {
        $source = Resolve-AssetSource -Name 'x' -BaseUrl 'https://example.test/rel/' -Version 'latest' -Repo 'o/r'
        $source.Kind | Should -Be 'url'
        $source.Location | Should -Be 'https://example.test/rel/x'
    }

    It 'resolves latest to the GitHub latest-download URL' {
        $source = Resolve-AssetSource -Name 'x' -Version 'latest' -Repo 'o/r'
        $source.Kind | Should -Be 'url'
        $source.Location | Should -Be 'https://github.com/o/r/releases/latest/download/x'
    }

    It 'resolves a tag to the GitHub tagged-download URL' {
        $source = Resolve-AssetSource -Name 'x' -Version 'v1.2.3' -Repo 'o/r'
        $source.Location | Should -Be 'https://github.com/o/r/releases/download/v1.2.3/x'
    }

    It 'prefixes v to a bare version so the URL names the tag the release workflow creates' {
        $source = Resolve-AssetSource -Name 'x' -Version '1.0.0' -Repo 'o/r'
        $source.Location | Should -Be 'https://github.com/o/r/releases/download/v1.0.0/x'
    }

    It 'keeps a version that already starts with v' {
        $source = Resolve-AssetSource -Name 'x' -Version 'v1.0.0' -Repo 'o/r'
        $source.Location | Should -Be 'https://github.com/o/r/releases/download/v1.0.0/x'
    }

    It 'prefixes v to a pre-release version' {
        $source = Resolve-AssetSource -Name 'x' -Version '1.0.0-rc.1' -Repo 'o/r'
        $source.Location | Should -Be 'https://github.com/o/r/releases/download/v1.0.0-rc.1/x'
    }

    It 'leaves latest unchanged' {
        $source = Resolve-AssetSource -Name 'x' -Version 'latest' -Repo 'o/r'
        $source.Location | Should -Be 'https://github.com/o/r/releases/latest/download/x'
    }

    It 'throws a run-from-a-release message when the repo placeholder is unreplaced and no BaseUrl is given' {
        { Resolve-AssetSource -Name 'x' -Version 'latest' -Repo '__HUDDLE_REPO__' } | Should -Throw '*release*'
    }

    It 'still accepts a BaseUrl when the repo placeholder is unreplaced' {
        $source = Resolve-AssetSource -Name 'x' -BaseUrl $TestDrive -Version 'latest' -Repo '__HUDDLE_REPO__'
        $source.Kind | Should -Be 'file'
    }

    It 'rejects a BaseUrl that is neither https nor an existing folder' {
        { Resolve-AssetSource -Name 'x' -BaseUrl (Join-Path $TestDrive 'missing') -Version 'latest' -Repo 'o/r' } | Should -Throw
    }
}

Describe 'Write-Step' {
    It 'formats an ok step' {
        $lines = Get-HostLines { Write-Step -Status 'ok' -Name 'node' -Detail 'v24' }
        $lines | Should -Be @('[ok] node - v24')
    }

    It 'formats a skip step' {
        $lines = Get-HostLines { Write-Step -Status 'skip' -Name 'node' -Detail 'already satisfied' }
        $lines | Should -Be @('[skip] node - already satisfied')
    }

    It 'formats a working step' {
        $lines = Get-HostLines { Write-Step -Status '..' -Name 'node' -Detail 'working' }
        $lines | Should -Be @('[..] node - working')
    }

    It 'formats a failed step with an indented fix line' {
        $lines = Get-HostLines { Write-Step -Status '!!' -Name 'tar' -Detail 'missing' -Fix 'install tar' }
        $lines | Should -Be @('[!!] tar - missing', '     fix: install tar')
    }

    It 'omits the fix line when no fix is given' {
        $lines = Get-HostLines { Write-Step -Status '!!' -Name 'tar' -Detail 'missing' }
        $lines.Count | Should -Be 1
    }
}

Describe 'ExitCodes' {
    It 'pins the exit code contract' {
        $script:ExitCodes.Success | Should -Be 0
        $script:ExitCodes.StepFailed | Should -Be 1
        $script:ExitCodes.PrerequisitesUnmet | Should -Be 2
        $script:ExitCodes.BadUsage | Should -Be 3
    }
}

Describe 'Test-Prerequisites' {
    BeforeAll {
        function Get-PrereqItem {
            param($Items, [string]$Name)
            return @($Items | Where-Object { $_.Name -eq $Name })[0]
        }
    }

    BeforeEach {
        Mock Get-OsBuild { 22631 }
        Mock Get-HostArchitecture { 'AMD64' }
        Mock Test-CommandAvailable { $true }
        Mock Get-FreeDiskMb { 100000 }
        Mock Test-UrlReachable { $true }
        $paths = Resolve-InstallPaths -InstallRoot (Join-Path $TestDrive 'inst') -DataRoot (Join-Path $TestDrive 'data')
    }

    It 'passes every item when everything is good' {
        $items = @(Test-Prerequisites -Paths $paths -BaseUrl '')
        $items.Count | Should -BeGreaterThan 5
        @($items | Where-Object { -not $_.Ok }).Count | Should -Be 0
    }

    It 'returns Name, Ok, Detail and Fix on every item' {
        $items = @(Test-Prerequisites -Paths $paths -BaseUrl '')
        foreach ($item in $items) {
            $item.PSObject.Properties.Name | Should -Contain 'Name'
            $item.PSObject.Properties.Name | Should -Contain 'Ok'
            $item.PSObject.Properties.Name | Should -Contain 'Detail'
            $item.PSObject.Properties.Name | Should -Contain 'Fix'
        }
    }

    It 'fails the OS item below the minimum build and offers a fix' {
        Mock Get-OsBuild { 17000 }
        $item = Get-PrereqItem (Test-Prerequisites -Paths $paths -BaseUrl '') 'OS'
        $item.Ok | Should -BeFalse
        $item.Fix | Should -Not -BeNullOrEmpty
    }

    It 'accepts exactly the minimum build' {
        Mock Get-OsBuild { 17763 }
        (Get-PrereqItem (Test-Prerequisites -Paths $paths -BaseUrl '') 'OS').Ok | Should -BeTrue
    }

    It 'allows ARM64, which gets its own native build' {
        Mock Get-HostArchitecture { 'ARM64' }
        $item = Get-PrereqItem (Test-Prerequisites -Paths $paths -BaseUrl '') 'CPU'
        $item.Ok | Should -BeTrue
        $item.Detail | Should -Be 'ARM64'
    }

    It 'fails an x86 CPU' {
        Mock Get-HostArchitecture { 'x86' }
        $item = Get-PrereqItem (Test-Prerequisites -Paths $paths -BaseUrl '') 'CPU'
        $item.Ok | Should -BeFalse
        $item.Fix | Should -Not -BeNullOrEmpty
    }

    It 'fails when tar is missing' {
        Mock Test-CommandAvailable { $false }
        $item = Get-PrereqItem (Test-Prerequisites -Paths $paths -BaseUrl '') 'tar'
        $item.Ok | Should -BeFalse
        $item.Fix | Should -Not -BeNullOrEmpty
    }

    It 'fails when free disk space is below the minimum' {
        Mock Get-FreeDiskMb { 500 }
        $item = Get-PrereqItem (Test-Prerequisites -Paths $paths -BaseUrl '') 'Disk space'
        $item.Ok | Should -BeFalse
        $item.Fix | Should -Not -BeNullOrEmpty
    }

    It 'reports an unreachable host and still runs the other checks' {
        Mock Test-UrlReachable { $false } -ParameterFilter { $Url -like '*nodejs.org*' }
        Mock Get-OsBuild { 17000 }
        $items = @(Test-Prerequisites -Paths $paths -BaseUrl '')
        (Get-PrereqItem $items 'Network: nodejs.org').Ok | Should -BeFalse
        (Get-PrereqItem $items 'Network: nodejs.org').Fix | Should -Not -BeNullOrEmpty
        (Get-PrereqItem $items 'Network: github.com').Ok | Should -BeTrue
        (Get-PrereqItem $items 'Network: registry.npmjs.org').Ok | Should -BeTrue
        (Get-PrereqItem $items 'OS').Ok | Should -BeFalse
        Should -Invoke Test-UrlReachable -Times 3 -Exactly
    }

    It 'makes no network probe when BaseUrl is a folder' {
        $items = @(Test-Prerequisites -Paths $paths -BaseUrl $TestDrive)
        Should -Invoke Test-UrlReachable -Times 0 -Exactly
        @($items | Where-Object { -not $_.Ok }).Count | Should -Be 0
    }

    It 'still probes the network when BaseUrl is an https URL' {
        $null = Test-Prerequisites -Paths $paths -BaseUrl 'https://example.test/rel'
        Should -Invoke Test-UrlReachable -Times 3 -Exactly
    }

    It 'creates no directory' {
        $null = Test-Prerequisites -Paths $paths -BaseUrl ''
        Test-Path -LiteralPath $paths.InstallRoot | Should -BeFalse
        Test-Path -LiteralPath $paths.DataRoot | Should -BeFalse
    }
}

Describe 'Show-Prerequisites' {
    It 'prints one line per passing item' {
        $items = @(
            [pscustomobject]@{ Name = 'OS'; Ok = $true; Detail = 'build 22631'; Fix = '' }
            [pscustomobject]@{ Name = 'CPU'; Ok = $true; Detail = 'AMD64'; Fix = '' }
        )
        $lines = Get-HostLines { Show-Prerequisites -Items $items }
        $lines.Count | Should -Be 2
        $lines[0] | Should -Be '[ok] OS - build 22631'
    }

    It 'prints a failing item as [!!] followed by its fix line' {
        $items = @([pscustomobject]@{ Name = 'tar'; Ok = $false; Detail = 'tar.exe not found'; Fix = 'install tar' })
        $lines = Get-HostLines { Show-Prerequisites -Items $items }
        $lines | Should -Be @('[!!] tar - tar.exe not found', '     fix: install tar')
    }
}

Describe 'Invoke-Main -CheckOnly' {
    BeforeEach {
        Mock Get-OsBuild { 22631 }
        Mock Get-HostArchitecture { 'AMD64' }
        Mock Test-CommandAvailable { $true }
        Mock Get-FreeDiskMb { 100000 }
        Mock Test-UrlReachable { $true }
        $installRoot = Join-Path $TestDrive 'inst'
        $dataRoot = Join-Path $TestDrive 'data'
    }

    It 'exits 0 when every prerequisite is met and creates no directory' {
        $code = Invoke-Main -CheckOnly -BaseUrl $TestDrive -InstallRoot $installRoot -DataRoot $dataRoot 6>$null
        $code | Should -Be 0
        Test-Path -LiteralPath $installRoot | Should -BeFalse
        Test-Path -LiteralPath $dataRoot | Should -BeFalse
    }

    It 'exits 2 when a prerequisite is unmet and creates no directory' {
        Mock Get-OsBuild { 17000 }
        $code = Invoke-Main -CheckOnly -BaseUrl $TestDrive -InstallRoot $installRoot -DataRoot $dataRoot 6>$null
        $code | Should -Be 2
        Test-Path -LiteralPath $installRoot | Should -BeFalse
        Test-Path -LiteralPath $dataRoot | Should -BeFalse
    }

    It 'prints a table through Write-Step' {
        $lines = Get-HostLines { $null = Invoke-Main -CheckOnly -BaseUrl $TestDrive -InstallRoot $installRoot -DataRoot $dataRoot }
        $lines.Count | Should -BeGreaterThan 5
        $lines[0] | Should -Match '^\[(ok|!!)\] '
    }

    It 'exits 3 for a BaseUrl that is neither https nor an existing folder' {
        $code = Invoke-Main -CheckOnly -BaseUrl (Join-Path $TestDrive 'missing') -InstallRoot $installRoot -DataRoot $dataRoot 6>$null
        $code | Should -Be 3
    }
}

Describe 'Prerequisite seams' {
    It 'Get-OsBuild returns the running build number' {
        Get-OsBuild | Should -BeGreaterThan 0
    }

    It 'Get-HostArchitecture returns a non-empty name' {
        Get-HostArchitecture | Should -Not -BeNullOrEmpty
    }

    It 'Test-CommandAvailable is false for an unknown command' {
        Test-CommandAvailable -Name 'huddle-no-such-command-xyz' | Should -BeFalse
    }

    It 'Test-CommandAvailable is true for a known command' {
        Test-CommandAvailable -Name 'Get-Command' | Should -BeTrue
    }

    It 'Get-FreeDiskMb measures the nearest existing ancestor of a missing path' {
        Get-FreeDiskMb -Path (Join-Path $TestDrive 'a\b\c') | Should -BeGreaterThan 0
    }
}

Describe 'Resolve-Options' {
    BeforeAll {
        $optionVars = @('HUDDLE_VERSION', 'HUDDLE_BASE_URL', 'HUDDLE_INSTALL_ROOT', 'HUDDLE_DATA_ROOT', 'HUDDLE_CHECK_ONLY', 'HUDDLE_UNINSTALL', 'HUDDLE_PURGE_DATA', 'HUDDLE_FORCE', 'HUDDLE_NO_LAUNCH', 'HUDDLE_NO_SHELL_INTEGRATION')
    }

    It 'NoShellIntegration is off by default, on from HUDDLE_NO_SHELL_INTEGRATION, and an explicit parameter wins' {
        (Resolve-Options -Bound @{}).NoShellIntegration | Should -BeFalse
        [Environment]::SetEnvironmentVariable('HUDDLE_NO_SHELL_INTEGRATION', '1')
        (Resolve-Options -Bound @{}).NoShellIntegration | Should -BeTrue
        (Resolve-Options -Bound @{ NoShellIntegration = [switch]::new($false) }).NoShellIntegration | Should -BeFalse
        [Environment]::SetEnvironmentVariable('HUDDLE_NO_SHELL_INTEGRATION', '0')
        (Resolve-Options -Bound @{}).NoShellIntegration | Should -BeFalse
        (Resolve-Options -Bound @{ NoShellIntegration = [switch]::new($true) }).NoShellIntegration | Should -BeTrue
    }

    BeforeEach {
        $saved = @{}
        foreach ($name in $optionVars) {
            $saved[$name] = [Environment]::GetEnvironmentVariable($name)
            [Environment]::SetEnvironmentVariable($name, $null)
        }
    }

    AfterEach {
        foreach ($name in $optionVars) {
            [Environment]::SetEnvironmentVariable($name, $saved[$name])
        }
    }

    It 'uses the defaults when nothing is set' {
        $o = Resolve-Options -Bound @{}
        $o.Version | Should -Be 'latest'
        $o.BaseUrl | Should -Be ''
        $o.InstallRoot | Should -Be ''
        $o.DataRoot | Should -Be ''
        $o.CheckOnly | Should -BeFalse
        $o.Uninstall | Should -BeFalse
        $o.PurgeData | Should -BeFalse
        $o.Force | Should -BeFalse
        $o.NoLaunch | Should -BeFalse
    }

    It 'reads the string options from the environment when the parameter is absent' {
        $env:HUDDLE_VERSION = 'v9.9.9'
        $env:HUDDLE_BASE_URL = 'https://example.test/x'
        $env:HUDDLE_INSTALL_ROOT = 'C:\env\inst'
        $env:HUDDLE_DATA_ROOT = 'C:\env\data'
        $o = Resolve-Options -Bound @{}
        $o.Version | Should -Be 'v9.9.9'
        $o.BaseUrl | Should -Be 'https://example.test/x'
        $o.InstallRoot | Should -Be 'C:\env\inst'
        $o.DataRoot | Should -Be 'C:\env\data'
    }

    It 'lets an explicit parameter win over the environment' {
        $env:HUDDLE_VERSION = 'v9.9.9'
        $env:HUDDLE_BASE_URL = 'https://example.test/x'
        $env:HUDDLE_INSTALL_ROOT = 'C:\env\inst'
        $env:HUDDLE_DATA_ROOT = 'C:\env\data'
        $o = Resolve-Options -Bound @{ Version = 'v1'; BaseUrl = 'C:\p'; InstallRoot = 'C:\pi'; DataRoot = 'C:\pd' }
        $o.Version | Should -Be 'v1'
        $o.BaseUrl | Should -Be 'C:\p'
        $o.InstallRoot | Should -Be 'C:\pi'
        $o.DataRoot | Should -Be 'C:\pd'
    }

    It 'switches a switch on for any non-empty value other than 0' {
        $env:HUDDLE_CHECK_ONLY = '1'
        $env:HUDDLE_UNINSTALL = 'true'
        $env:HUDDLE_PURGE_DATA = 'yes'
        $env:HUDDLE_FORCE = 'x'
        $env:HUDDLE_NO_LAUNCH = '1'
        $o = Resolve-Options -Bound @{}
        $o.CheckOnly | Should -BeTrue
        $o.Uninstall | Should -BeTrue
        $o.PurgeData | Should -BeTrue
        $o.Force | Should -BeTrue
        $o.NoLaunch | Should -BeTrue
    }

    It 'treats 0 and an empty value as off' {
        $env:HUDDLE_CHECK_ONLY = '0'
        $env:HUDDLE_UNINSTALL = ''
        $o = Resolve-Options -Bound @{}
        $o.CheckOnly | Should -BeFalse
        $o.Uninstall | Should -BeFalse
    }

    It 'lets an explicit switch win over the environment, including -Switch:$false' {
        $env:HUDDLE_CHECK_ONLY = '1'
        $env:HUDDLE_FORCE = '0'
        $o = Resolve-Options -Bound @{ CheckOnly = [switch]::new($false); Force = [switch]::new($true) }
        $o.CheckOnly | Should -BeFalse
        $o.Force | Should -BeTrue
    }

    It 'is used by Invoke-Main: HUDDLE_BASE_URL naming a missing folder gives exit 3' {
        $env:HUDDLE_BASE_URL = Join-Path $TestDrive 'missing'
        $code = Invoke-Main 6>$null
        $code | Should -Be 3
    }
}

Describe 'Read-Sums' {
    BeforeAll {
        $script:HashA = ('a' * 64)
        $script:HashB = ('0123456789abcdef' * 4)
    }

    It 'parses a two-line SHA256SUMS (two-space separator) into a name-to-hash table' {
        $text = $script:HashA + '  huddle-win-x64.zip' + "`n" + $script:HashB + '  install.ps1' + "`n"
        $sums = Read-Sums -Text $text
        $sums.Count | Should -Be 2
        $sums['huddle-win-x64.zip'] | Should -Be $script:HashA
        $sums['install.ps1'] | Should -Be $script:HashB
    }

    It 'tolerates CRLF line endings' {
        $text = $script:HashA + '  huddle-win-x64.zip' + "`r`n" + $script:HashB + '  install.ps1' + "`r`n"
        $sums = Read-Sums -Text $text
        $sums.Count | Should -Be 2
        $sums['huddle-win-x64.zip'] | Should -Be $script:HashA
        $sums['install.ps1'] | Should -Be $script:HashB
    }

    It 'ignores blank lines' {
        $text = "`r`n" + $script:HashA + '  huddle-win-x64.zip' + "`r`n`r`n   `r`n" + $script:HashB + '  install.ps1'
        $sums = Read-Sums -Text $text
        $sums.Count | Should -Be 2
        $sums['install.ps1'] | Should -Be $script:HashB
    }

    It 'stores hashes in lower case' {
        $sums = Read-Sums -Text (('ABCDEF0123456789' * 4) + '  x.zip')
        $sums['x.zip'] | Should -Be ('abcdef0123456789' * 4)
    }

    It 'returns an empty table for empty text' {
        $sums = Read-Sums -Text ''
        $sums.Count | Should -Be 0
    }
}

Describe 'Get-ExpectedHash' {
    It 'returns the hash listed for the name' {
        $sums = @{ 'huddle-win-x64.zip' = ('b' * 64) }
        Get-ExpectedHash -Sums $sums -Name 'huddle-win-x64.zip' | Should -Be ('b' * 64)
    }

    It 'throws when the name is not listed' {
        $sums = @{ 'huddle-win-x64.zip' = ('b' * 64) }
        { Get-ExpectedHash -Sums $sums -Name 'other.zip' } | Should -Throw "*'other.zip' is not listed in SHA256SUMS*"
    }
}

Describe 'Get-FileSha256' {
    It 'returns the lower-case hex SHA-256 of the file' {
        $path = Join-Path $TestDrive 'abc.txt'
        [System.IO.File]::WriteAllBytes($path, [System.Text.Encoding]::ASCII.GetBytes('abc'))
        Get-FileSha256 -Path $path | Should -BeExactly 'ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad'
    }
}

Describe 'Get-VerifiedAsset' {
    BeforeAll {
        # Independent of the code under test: hash the fixture bytes directly.
        function Get-TestHash {
            param([byte[]]$Bytes)
            $sha = [System.Security.Cryptography.SHA256]::Create()
            try {
                return (([System.BitConverter]::ToString($sha.ComputeHash($Bytes))).Replace('-', '')).ToLowerInvariant()
            }
            finally {
                $sha.Dispose()
            }
        }
    }

    BeforeEach {
        $script:Fixture = Join-Path $TestDrive 'fixture.zip'
        $script:GoodBytes = [System.Text.Encoding]::ASCII.GetBytes('the good archive')
        [System.IO.File]::WriteAllBytes($script:Fixture, $script:GoodBytes)
        $script:GoodHash = Get-TestHash -Bytes $script:GoodBytes
        $script:BadBytes = [System.Text.Encoding]::ASCII.GetBytes('a corrupted archive')
        $script:BadHash = Get-TestHash -Bytes $script:BadBytes
        $script:Cache = Join-Path $TestDrive ('cache-' + [guid]::NewGuid().ToString('N'))
        $script:UrlSource = [pscustomobject]@{ Kind = 'url'; Location = 'https://example.invalid/huddle-win-x64.zip' }
        $script:Attempts = 0
        Mock Start-Sleep { }
        Mock Invoke-Download { Copy-Item -LiteralPath $script:Fixture -Destination $OutFile }
    }

    It 'downloads into the cache and returns the cache path when the hash matches' {
        $path = Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:GoodHash -Source $script:UrlSource -CacheDir $script:Cache
        $path | Should -Be (Join-Path $script:Cache 'huddle-win-x64.zip')
        Test-Path -LiteralPath $path | Should -BeTrue
        Get-TestHash -Bytes ([System.IO.File]::ReadAllBytes($path)) | Should -Be $script:GoodHash
        Should -Invoke Invoke-Download -Times 1 -Exactly
        Should -Invoke Invoke-Download -Times 1 -Exactly -ParameterFilter { $Url -eq 'https://example.invalid/huddle-win-x64.zip' }
    }

    It 'leaves no .partial file behind after a successful download' {
        $null = Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:GoodHash -Source $script:UrlSource -CacheDir $script:Cache
        Test-Path -LiteralPath (Join-Path $script:Cache 'huddle-win-x64.zip.partial') | Should -BeFalse
    }

    It 'compares the expected hash case-insensitively' {
        $path = Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:GoodHash.ToUpperInvariant() -Source $script:UrlSource -CacheDir $script:Cache
        Test-Path -LiteralPath $path | Should -BeTrue
    }

    It 'skips the download when the cached file already has the right hash' {
        New-Item -ItemType Directory -Path $script:Cache | Out-Null
        Copy-Item -LiteralPath $script:Fixture -Destination (Join-Path $script:Cache 'huddle-win-x64.zip')
        $path = Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:GoodHash -Source $script:UrlSource -CacheDir $script:Cache
        $path | Should -Be (Join-Path $script:Cache 'huddle-win-x64.zip')
        Should -Invoke Invoke-Download -Times 0 -Exactly
    }

    It 're-downloads when the cached file has the wrong hash' {
        New-Item -ItemType Directory -Path $script:Cache | Out-Null
        $cached = Join-Path $script:Cache 'huddle-win-x64.zip'
        [System.IO.File]::WriteAllBytes($cached, $script:BadBytes)
        $path = Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:GoodHash -Source $script:UrlSource -CacheDir $script:Cache
        Should -Invoke Invoke-Download -Times 1 -Exactly
        Get-TestHash -Bytes ([System.IO.File]::ReadAllBytes($path)) | Should -Be $script:GoodHash
    }

    It 'throws on a hash mismatch, names both hashes and leaves no file under the final or .partial name' {
        Mock Invoke-Download { [System.IO.File]::WriteAllBytes($OutFile, $script:BadBytes) }
        $message = ''
        try {
            $null = Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:GoodHash -Source $script:UrlSource -CacheDir $script:Cache
        }
        catch {
            $message = $_.Exception.Message
        }

        $message | Should -Not -BeNullOrEmpty
        $message | Should -BeLike ('*' + $script:GoodHash + '*')
        $message | Should -BeLike ('*' + $script:BadHash + '*')
        Test-Path -LiteralPath (Join-Path $script:Cache 'huddle-win-x64.zip') | Should -BeFalse
        Test-Path -LiteralPath (Join-Path $script:Cache 'huddle-win-x64.zip.partial') | Should -BeFalse
    }

    It 'retries a transient failure: two failures then success makes 3 calls and succeeds' {
        Mock Invoke-Download {
            $script:Attempts = $script:Attempts + 1
            if ($script:Attempts -le 2) {
                throw 'transient network error'
            }

            Copy-Item -LiteralPath $script:Fixture -Destination $OutFile
        }

        $path = Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:GoodHash -Source $script:UrlSource -CacheDir $script:Cache
        Should -Invoke Invoke-Download -Times 3 -Exactly
        Test-Path -LiteralPath $path | Should -BeTrue
    }

    It 'backs off 1 s then 3 s between attempts' {
        Mock Invoke-Download { throw 'transient network error' }
        { Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:GoodHash -Source $script:UrlSource -CacheDir $script:Cache } | Should -Throw
        Should -Invoke Start-Sleep -Times 2 -Exactly
        Should -Invoke Start-Sleep -Times 1 -Exactly -ParameterFilter { $Seconds -eq 1 }
        Should -Invoke Start-Sleep -Times 1 -Exactly -ParameterFilter { $Seconds -eq 3 }
    }

    It 'throws after 3 failed attempts' {
        Mock Invoke-Download { throw 'transient network error' }
        { Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:GoodHash -Source $script:UrlSource -CacheDir $script:Cache } | Should -Throw '*transient network error*'
        Should -Invoke Invoke-Download -Times 3 -Exactly
        Test-Path -LiteralPath (Join-Path $script:Cache 'huddle-win-x64.zip') | Should -BeFalse
    }

    It 'copies a file-kind source instead of downloading it' {
        $source = [pscustomobject]@{ Kind = 'file'; Location = $script:Fixture }
        $path = Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:GoodHash -Source $source -CacheDir $script:Cache
        Should -Invoke Invoke-Download -Times 0 -Exactly
        $path | Should -Be (Join-Path $script:Cache 'huddle-win-x64.zip')
        Get-TestHash -Bytes ([System.IO.File]::ReadAllBytes($path)) | Should -Be $script:GoodHash
        Test-Path -LiteralPath $script:Fixture | Should -BeTrue
    }

    It 'rejects a file-kind source with the wrong hash and leaves nothing in the cache under the final name' {
        $source = [pscustomobject]@{ Kind = 'file'; Location = $script:Fixture }
        { Get-VerifiedAsset -Name 'huddle-win-x64.zip' -ExpectedSha256 $script:BadHash -Source $source -CacheDir $script:Cache } | Should -Throw ('*' + $script:BadHash + '*')
        Test-Path -LiteralPath (Join-Path $script:Cache 'huddle-win-x64.zip') | Should -BeFalse
    }
}

Describe 'Invoke-Download seam' {
    It 'is a function with Url and OutFile parameters' {
        $command = Get-Command Invoke-Download -CommandType Function
        $command.Parameters.ContainsKey('Url') | Should -BeTrue
        $command.Parameters.ContainsKey('OutFile') | Should -BeTrue
    }
}

Describe 'Read-InstallState' {
    It 'returns $null for a missing file' {
        Read-InstallState -Path (Join-Path $TestDrive 'no-such-state.json') | Should -BeNullOrEmpty
    }

    It 'returns $null for an empty file' {
        $path = Join-Path $TestDrive 'empty-state.json'
        [System.IO.File]::WriteAllBytes($path, [byte[]]@())
        Read-InstallState -Path $path | Should -BeNullOrEmpty
    }

    It 'returns $null for a whitespace-only file' {
        $path = Join-Path $TestDrive 'blank-state.json'
        [System.IO.File]::WriteAllText($path, "  `r`n  ")
        Read-InstallState -Path $path | Should -BeNullOrEmpty
    }

    It 'returns $null for malformed JSON' {
        $path = Join-Path $TestDrive 'bad-state.json'
        [System.IO.File]::WriteAllText($path, '{ "schema": "1", "version": ')
        Read-InstallState -Path $path | Should -BeNullOrEmpty
    }

    It 'returns $null when the JSON is not an object' {
        $path = Join-Path $TestDrive 'array-state.json'
        [System.IO.File]::WriteAllText($path, '[1, 2, 3]')
        Read-InstallState -Path $path | Should -BeNullOrEmpty
    }
}

Describe 'Write-InstallState' {
    BeforeEach {
        $script:StatePath = Join-Path $TestDrive ('state-' + [guid]::NewGuid().ToString('N') + '.json')
        $script:Full = @{
            version     = 'v1.2.3'
            appSha256   = ('a' * 64)
            nodeVersion = 'v24.21.0'
            lockSha256  = ('b' * 64)
        }
    }

    It 'round-trips version, appSha256, nodeVersion and lockSha256 with schema 1' {
        Write-InstallState -Path $script:StatePath -State $script:Full
        $state = Read-InstallState -Path $script:StatePath
        $state | Should -Not -BeNullOrEmpty
        $state.schema | Should -BeExactly '1'
        $state.version | Should -Be 'v1.2.3'
        $state.appSha256 | Should -Be ('a' * 64)
        $state.nodeVersion | Should -Be 'v24.21.0'
        $state.lockSha256 | Should -Be ('b' * 64)
    }

    It 'accepts the object that Read-InstallState returned, so a step can update one key' {
        Write-InstallState -Path $script:StatePath -State $script:Full
        $state = Read-InstallState -Path $script:StatePath
        $state.appSha256 = ('c' * 64)
        Write-InstallState -Path $script:StatePath -State $state
        $again = Read-InstallState -Path $script:StatePath
        $again.appSha256 | Should -Be ('c' * 64)
        $again.nodeVersion | Should -Be 'v24.21.0'
        $again.schema | Should -BeExactly '1'
    }

    It 'leaves no .tmp file behind' {
        Write-InstallState -Path $script:StatePath -State $script:Full
        Test-Path -LiteralPath ($script:StatePath + '.tmp') | Should -BeFalse
        Test-Path -LiteralPath $script:StatePath | Should -BeTrue
    }

    It 'overwrites an existing state file' {
        Write-InstallState -Path $script:StatePath -State $script:Full
        $second = @{ version = 'v2.0.0'; appSha256 = ('d' * 64); nodeVersion = 'v24.21.0'; lockSha256 = ('e' * 64) }
        Write-InstallState -Path $script:StatePath -State $second
        (Read-InstallState -Path $script:StatePath).version | Should -Be 'v2.0.0'
        Test-Path -LiteralPath ($script:StatePath + '.tmp') | Should -BeFalse
    }

    It 'writes ASCII with no byte order mark' {
        Write-InstallState -Path $script:StatePath -State $script:Full
        $bytes = [System.IO.File]::ReadAllBytes($script:StatePath)
        $bytes.Length | Should -BeGreaterThan 0
        @($bytes | Where-Object { $_ -gt 127 }).Count | Should -Be 0
    }

    It 'creates the parent folder when it does not exist' {
        $nested = Join-Path $TestDrive ('nested-' + [guid]::NewGuid().ToString('N') + '\install-state.json')
        Write-InstallState -Path $nested -State $script:Full
        (Read-InstallState -Path $nested).version | Should -Be 'v1.2.3'
    }
}

Describe 'Test-StepSatisfied' {
    BeforeAll {
        $script:SampleState = [pscustomobject]@{ schema = '1'; version = 'v1.2.3'; appSha256 = ('ab' * 32); nodeVersion = 'v24.21.0' }
    }

    It 'is true on an exact match' {
        Test-StepSatisfied -State $script:SampleState -Key 'appSha256' -Expected ('ab' * 32) | Should -BeTrue
    }

    It 'is true when only the case differs' {
        Test-StepSatisfied -State $script:SampleState -Key 'appSha256' -Expected ('AB' * 32) | Should -BeTrue
    }

    It 'is false on a different value' {
        Test-StepSatisfied -State $script:SampleState -Key 'appSha256' -Expected ('cd' * 32) | Should -BeFalse
    }

    It 'is false on a partial match' {
        Test-StepSatisfied -State $script:SampleState -Key 'nodeVersion' -Expected 'v24.21' | Should -BeFalse
    }

    It 'is false when the state is $null' {
        Test-StepSatisfied -State $null -Key 'appSha256' -Expected ('ab' * 32) | Should -BeFalse
    }

    It 'is false when the key is not in the state' {
        Test-StepSatisfied -State $script:SampleState -Key 'lockSha256' -Expected ('ab' * 32) | Should -BeFalse
    }

    It 'is false when the expected value is empty' {
        Test-StepSatisfied -State $script:SampleState -Key 'appSha256' -Expected '' | Should -BeFalse
    }
}

Describe 'Stop-HuddleIfRunning' {
    BeforeEach {
        $script:StopRoot = Join-Path $TestDrive ('stop-' + [guid]::NewGuid().ToString('N'))
        $script:StopPaths = Resolve-InstallPaths -InstallRoot (Join-Path $script:StopRoot 'install') -DataRoot (Join-Path $script:StopRoot 'data-root')
        $script:RecordPath = Join-Path $script:StopPaths.DataRoot 'data\instance.json'
        Mock Invoke-HuddleStop { return 0 }
        Mock Test-ProcessRunning { return $false }
        Mock Stop-HuddleProcess { }
        Mock Wait-HuddleProcessExit { return $false }
    }

    It 'waits up to 10 seconds for the process to exit before declaring it still running' {
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:RecordPath) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:RecordPath, '{"url":"http://127.0.0.1:5000","stopToken":"t","pid":4242}')
        Mock Test-ProcessRunning { return $true }
        Mock Wait-HuddleProcessExit { return $false }
        { Stop-HuddleIfRunning -Paths $script:StopPaths } | Should -Throw '*still running*'
        Should -Invoke Wait-HuddleProcessExit -Times 1 -Exactly -ParameterFilter { $ProcessId -eq 4242 -and $TimeoutSec -eq 10 }
    }

    It 'does not throw and does not end the process when it exits during the wait' {
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:RecordPath) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:RecordPath, '{"url":"http://127.0.0.1:5000","stopToken":"t","pid":4242}')
        Mock Test-ProcessRunning { return $true }
        Mock Wait-HuddleProcessExit { return $true }
        Stop-HuddleIfRunning -Paths $script:StopPaths 6>$null | Should -BeTrue
        Should -Invoke Stop-HuddleProcess -Times 0 -Exactly
    }

    It 'the still-running message names -Force and the HUDDLE_FORCE variable for iex users' {
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:RecordPath) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:RecordPath, '{"url":"http://127.0.0.1:5000","stopToken":"t","pid":4242}')
        Mock Test-ProcessRunning { return $true }
        { Stop-HuddleIfRunning -Paths $script:StopPaths } | Should -Throw "*-Force*`$env:HUDDLE_FORCE='1'*"
    }

    It 'never calls Invoke-HuddleStop when no instance record exists' {
        Stop-HuddleIfRunning -Paths $script:StopPaths | Should -BeFalse
        Should -Invoke Invoke-HuddleStop -Times 0 -Exactly
    }

    It 'calls Invoke-HuddleStop once when an instance record exists and returns true' {
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:RecordPath) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:RecordPath, '{"url":"http://127.0.0.1:5000","stopToken":"t","pid":4242}')
        Stop-HuddleIfRunning -Paths $script:StopPaths | Should -BeTrue
        Should -Invoke Invoke-HuddleStop -Times 1 -Exactly
        Should -Invoke Stop-HuddleProcess -Times 0 -Exactly
    }

    It 'throws a clear message when the process survives and -Force is not given' {
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:RecordPath) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:RecordPath, '{"url":"http://127.0.0.1:5000","stopToken":"t","pid":4242}')
        Mock Test-ProcessRunning { return $true }
        { Stop-HuddleIfRunning -Paths $script:StopPaths } | Should -Throw '*still running*-Force*'
        Should -Invoke Stop-HuddleProcess -Times 0 -Exactly
    }

    It 'ends the surviving process with -Force' {
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:RecordPath) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:RecordPath, '{"url":"http://127.0.0.1:5000","stopToken":"t","pid":4242}')
        Mock Test-ProcessRunning { return $true } -ParameterFilter { $ProcessId -eq 4242 }
        Stop-HuddleIfRunning -Paths $script:StopPaths -Force | Should -BeTrue
        Should -Invoke Stop-HuddleProcess -Times 1 -Exactly -ParameterFilter { $ProcessId -eq 4242 }
    }

    It 'throws when the stop request failed and the record has no usable pid, unless -Force' {
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:RecordPath) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:RecordPath, '{"url":"http://127.0.0.1:5000"}')
        Mock Invoke-HuddleStop { return 1 }
        { Stop-HuddleIfRunning -Paths $script:StopPaths } | Should -Throw '*exit code 1*'
        Stop-HuddleIfRunning -Paths $script:StopPaths -Force 3>$null | Should -BeTrue
    }
}

Describe 'Wait-HuddleProcessExit seam' {
    It 'returns true at once when the process is gone' {
        Mock Test-ProcessRunning { return $false }
        Wait-HuddleProcessExit -ProcessId 4242 -TimeoutSec 5 | Should -BeTrue
    }

    It 'returns false after the timeout when the process stays' {
        Mock Test-ProcessRunning { return $true }
        $watch = [System.Diagnostics.Stopwatch]::StartNew()
        Wait-HuddleProcessExit -ProcessId 4242 -TimeoutSec 1 | Should -BeFalse
        $watch.Elapsed.TotalSeconds | Should -BeGreaterOrEqual 0.9
        $watch.Elapsed.TotalSeconds | Should -BeLessThan 5
    }
}

Describe 'Install seams' {
    BeforeEach {
        $script:SeamRoot = Join-Path $TestDrive ('seam-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $script:SeamRoot | Out-Null
        $script:SeamPaths = Resolve-InstallPaths -InstallRoot (Join-Path $script:SeamRoot 'install') -DataRoot (Join-Path $script:SeamRoot 'data-root')
        New-Item -ItemType Directory -Path $script:SeamPaths.InstallRoot | Out-Null
    }

    It 'Invoke-Tar extracts a zip archive into the destination' {
        $src = Join-Path $script:SeamRoot 'src'
        New-Item -ItemType Directory -Path (Join-Path $src 'app') -Force | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $src 'app\hello.txt'), 'hi')
        $zip = Join-Path $script:SeamRoot 'a.zip'
        Compress-Archive -Path (Join-Path $src '*') -DestinationPath $zip
        $dest = Join-Path $script:SeamRoot 'out'
        New-Item -ItemType Directory -Path $dest | Out-Null
        Invoke-Tar -Archive $zip -Destination $dest
        Test-Path -LiteralPath (Join-Path $dest 'app\hello.txt') | Should -BeTrue
    }

    It 'Invoke-Tar throws when the archive is not an archive' {
        $bad = Join-Path $script:SeamRoot 'bad.zip'
        [System.IO.File]::WriteAllText($bad, 'this is not a zip')
        $dest = Join-Path $script:SeamRoot 'out2'
        New-Item -ItemType Directory -Path $dest | Out-Null
        { Invoke-Tar -Archive $bad -Destination $dest } | Should -Throw '*Could not extract*bad.zip*'
    }

    It 'Invoke-HuddleStop runs the launcher with the stop verb and returns its exit code' {
        [System.IO.File]::WriteAllText($script:SeamPaths.LauncherPath, "@echo off`r`necho %1> `"%~dp0verb.txt`"`r`nexit /b 3`r`n")
        Invoke-HuddleStop -Paths $script:SeamPaths | Should -Be 3
        (Get-Content -LiteralPath (Join-Path $script:SeamPaths.InstallRoot 'verb.txt') -Raw).Trim() | Should -Be 'stop'
    }

    It 'Invoke-HuddleStop gives up after the time cap and returns -1' {
        [System.IO.File]::WriteAllText($script:SeamPaths.LauncherPath, "@echo off`r`nping -n 20 127.0.0.1 >nul`r`n")
        Invoke-HuddleStop -Paths $script:SeamPaths -TimeoutSeconds 1 | Should -Be -1
    }

    It 'Invoke-HuddleStop defaults to a 60 second cap' {
        (Get-Command Invoke-HuddleStop).Parameters['TimeoutSeconds'].ParameterType | Should -Be ([int])
        [IO.File]::ReadAllText($ScriptPath) | Should -Match '\[int\]\$TimeoutSeconds = 60'
    }

    It 'Test-ProcessRunning is false for a process that is not the Huddle app host' {
        Test-ProcessRunning -ProcessId $PID | Should -BeFalse
        Test-ProcessRunning -ProcessId 2147483000 | Should -BeFalse
    }
}

Describe 'Install-App' {
    BeforeAll {
        # Builds a release-shaped zip: app\Huddle.App.exe, tools\acp\package*.json, release-info.json.
        function New-TestArchive {
            param([string]$Path, [switch]$NoExe)
            $src = Join-Path $TestDrive ('src-' + [guid]::NewGuid().ToString('N'))
            New-Item -ItemType Directory -Path (Join-Path $src 'app') -Force | Out-Null
            New-Item -ItemType Directory -Path (Join-Path $src 'tools\acp') -Force | Out-Null
            if ($NoExe) {
                [System.IO.File]::WriteAllText((Join-Path $src 'app\readme.txt'), 'no exe here')
            }
            else {
                [System.IO.File]::WriteAllText((Join-Path $src 'app\Huddle.App.exe'), 'new exe')
            }
            [System.IO.File]::WriteAllText((Join-Path $src 'tools\acp\package.json'), '{}')
            [System.IO.File]::WriteAllText((Join-Path $src 'tools\acp\package-lock.json'), '{"lockfileVersion":3}')
            [System.IO.File]::WriteAllText((Join-Path $src 'release-info.json'), '{"nodeVersion":"24.21.0"}')
            Compress-Archive -Path (Join-Path $src '*') -DestinationPath $Path
        }

        # An installed tree from "the previous release".
        function New-OldInstall {
            param($Paths)
            New-Item -ItemType Directory -Path (Join-Path $Paths.InstallRoot 'app') -Force | Out-Null
            New-Item -ItemType Directory -Path (Join-Path $Paths.InstallRoot 'node') -Force | Out-Null
            New-Item -ItemType Directory -Path (Join-Path $Paths.InstallRoot 'tools\acp\node_modules') -Force | Out-Null
            [System.IO.File]::WriteAllText($Paths.ExePath, 'old exe')
            [System.IO.File]::WriteAllText((Join-Path $Paths.InstallRoot 'app\old.txt'), 'old only')
            [System.IO.File]::WriteAllText($Paths.NodeExe, 'old node')
            [System.IO.File]::WriteAllText((Join-Path $Paths.InstallRoot 'tools\acp\node_modules\marker.txt'), 'marker')
            [System.IO.File]::WriteAllText($Paths.LauncherPath, '@echo off')
            Write-InstallState -Path $Paths.StatePath -State @{ version = '0.9.0'; appSha256 = ('ab' * 32); nodeVersion = '24.21.0'; lockSha256 = ('cd' * 32) }
        }
    }

    BeforeEach {
        $script:RealMoveItem = Get-Command -Name Move-Item -CommandType Cmdlet
        $script:AppRoot = Join-Path $TestDrive ('app-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $script:AppRoot | Out-Null
        $script:AppPaths = Resolve-InstallPaths -InstallRoot (Join-Path $script:AppRoot 'install') -DataRoot (Join-Path $script:AppRoot 'data-root')
        $script:Staging = $script:AppPaths.InstallRoot + '.staging'
        $script:OldDir = $script:AppPaths.InstallRoot + '.old'
        $script:AppArchive = Join-Path $script:AppRoot 'huddle-win-x64.zip'
        New-TestArchive -Path $script:AppArchive
        $script:AppHash = (Get-FileHash -LiteralPath $script:AppArchive -Algorithm SHA256).Hash.ToLowerInvariant()
        Mock Invoke-Tar { Expand-Archive -LiteralPath $Archive -DestinationPath $Destination -Force }
        Mock Invoke-HuddleStop { return 0 }
        Mock Test-ProcessRunning { return $false }
        Mock Stop-HuddleProcess { }
    }

    It 'installs into an empty location and leaves no staging or old folder' {
        $result = Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null
        @($result).Count | Should -Be 1
        $result | Should -BeTrue
        Test-Path -LiteralPath $script:AppPaths.ExePath | Should -BeTrue
        Test-Path -LiteralPath $script:AppPaths.ReleaseInfoPath | Should -BeTrue
        Test-Path -LiteralPath (Join-Path $script:AppPaths.InstallRoot 'tools\acp\package-lock.json') | Should -BeTrue
        Test-Path -LiteralPath $script:Staging | Should -BeFalse
        Test-Path -LiteralPath $script:OldDir | Should -BeFalse
    }

    It 'does not write the install state itself' {
        $null = Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null
        Test-Path -LiteralPath $script:AppPaths.StatePath | Should -BeFalse
    }

    It 'skips the step when the state hash matches and the app host exists' {
        New-OldInstall -Paths $script:AppPaths
        $state = [pscustomobject]@{ appSha256 = $script:AppHash.ToUpperInvariant() }
        $lines = Get-HostLines { Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $state }
        ($lines -join "`n") | Should -Match '\[skip\] app'
        Should -Invoke Invoke-Tar -Times 0 -Exactly
        Should -Invoke Invoke-HuddleStop -Times 0 -Exactly
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'old exe'
    }

    It 'returns false when the step is skipped' {
        New-OldInstall -Paths $script:AppPaths
        $state = [pscustomobject]@{ appSha256 = $script:AppHash }
        $result = Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $state 6>$null
        @($result).Count | Should -Be 1
        $result | Should -BeFalse
    }

    It 'installs again when the hash matches but the app host is missing' {
        $state = [pscustomobject]@{ appSha256 = $script:AppHash }
        Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $state 6>$null | Should -BeTrue
        Test-Path -LiteralPath $script:AppPaths.ExePath | Should -BeTrue
    }

    It 'installs again when the state hash differs' {
        New-OldInstall -Paths $script:AppPaths
        $state = [pscustomobject]@{ appSha256 = ('ab' * 32) }
        Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $state 6>$null | Should -BeTrue
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'new exe'
    }

    It 'replaces app but carries node, the adapter node_modules and the state over on an upgrade' {
        New-OldInstall -Paths $script:AppPaths
        $null = Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State (Read-InstallState -Path $script:AppPaths.StatePath) 6>$null
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'new exe'
        Test-Path -LiteralPath (Join-Path $script:AppPaths.InstallRoot 'app\old.txt') | Should -BeFalse
        [System.IO.File]::ReadAllText($script:AppPaths.NodeExe) | Should -Be 'old node'
        [System.IO.File]::ReadAllText((Join-Path $script:AppPaths.InstallRoot 'tools\acp\node_modules\marker.txt')) | Should -Be 'marker'
        Test-Path -LiteralPath (Join-Path $script:AppPaths.InstallRoot 'tools\acp\package.json') | Should -BeTrue
        (Read-InstallState -Path $script:AppPaths.StatePath).nodeVersion | Should -Be '24.21.0'
        Test-Path -LiteralPath $script:AppPaths.LauncherPath | Should -BeTrue
        Test-Path -LiteralPath $script:Staging | Should -BeFalse
        Test-Path -LiteralPath $script:OldDir | Should -BeFalse
    }

    It 'throws and leaves the previous install untouched when the archive has no app host' {
        New-OldInstall -Paths $script:AppPaths
        $bad = Join-Path $script:AppRoot 'bad-win-x64.zip'
        New-TestArchive -Path $bad -NoExe
        { Install-App -Paths $script:AppPaths -Archive $bad -State $null 6>$null } | Should -Throw '*Huddle.App.exe*'
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'old exe'
        Test-Path -LiteralPath (Join-Path $script:AppPaths.InstallRoot 'app\old.txt') | Should -BeTrue
        [System.IO.File]::ReadAllText($script:AppPaths.NodeExe) | Should -Be 'old node'
        Test-Path -LiteralPath (Join-Path $script:AppPaths.InstallRoot 'tools\acp\node_modules\marker.txt') | Should -BeTrue
        Test-Path -LiteralPath $script:Staging | Should -BeFalse
        Test-Path -LiteralPath $script:OldDir | Should -BeFalse
        Should -Invoke Invoke-HuddleStop -Times 0 -Exactly
    }

    It 'restores the previous install when renaming the staging folder fails' {
        New-OldInstall -Paths $script:AppPaths
        Mock Move-Item { & $script:RealMoveItem @PesterBoundParameters }
        Mock Move-Item { throw 'simulated rename failure' } -ParameterFilter { $LiteralPath -eq $script:Staging }
        { Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null } | Should -Throw '*simulated rename failure*'
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'old exe'
        [System.IO.File]::ReadAllText($script:AppPaths.NodeExe) | Should -Be 'old node'
        [System.IO.File]::ReadAllText((Join-Path $script:AppPaths.InstallRoot 'tools\acp\node_modules\marker.txt')) | Should -Be 'marker'
        Test-Path -LiteralPath $script:AppPaths.StatePath | Should -BeTrue
        Test-Path -LiteralPath $script:Staging | Should -BeFalse
        Test-Path -LiteralPath $script:OldDir | Should -BeFalse
    }

    It 'restores the previous install when renaming it away fails' {
        New-OldInstall -Paths $script:AppPaths
        Mock Move-Item { & $script:RealMoveItem @PesterBoundParameters }
        Mock Move-Item { throw 'simulated rename failure' } -ParameterFilter { $Destination -eq $script:OldDir }
        { Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null } | Should -Throw '*simulated rename failure*'
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'old exe'
        [System.IO.File]::ReadAllText($script:AppPaths.NodeExe) | Should -Be 'old node'
        [System.IO.File]::ReadAllText((Join-Path $script:AppPaths.InstallRoot 'tools\acp\node_modules\marker.txt')) | Should -Be 'marker'
        Test-Path -LiteralPath $script:Staging | Should -BeFalse
        Test-Path -LiteralPath $script:OldDir | Should -BeFalse
    }

    It 'stops a running instance before replacing an install that changes' {
        New-OldInstall -Paths $script:AppPaths
        $record = Join-Path $script:AppPaths.DataRoot 'data\instance.json'
        New-Item -ItemType Directory -Path (Split-Path -Parent $record) -Force | Out-Null
        [System.IO.File]::WriteAllText($record, '{"url":"http://127.0.0.1:5000","stopToken":"t","pid":4242}')
        $null = Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null
        Should -Invoke Invoke-HuddleStop -Times 1 -Exactly
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'new exe'
    }

    It 'removes a stale staging folder left by an interrupted run' {
        New-Item -ItemType Directory -Path (Join-Path $script:Staging 'app') -Force | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $script:Staging 'app\junk.txt'), 'junk')
        [System.IO.File]::WriteAllText((Join-Path $script:Staging 'release-info.json'), '{}')
        $null = Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null
        Test-Path -LiteralPath $script:Staging | Should -BeFalse
        Test-Path -LiteralPath (Join-Path $script:AppPaths.InstallRoot 'app\junk.txt') | Should -BeFalse
        Test-Path -LiteralPath $script:AppPaths.ExePath | Should -BeTrue
    }

    It 'refuses an InstallRoot that is not a Huddle install and touches nothing' {
        New-Item -ItemType Directory -Path $script:AppPaths.InstallRoot | Out-Null
        $precious = Join-Path $script:AppPaths.InstallRoot 'precious.txt'
        [System.IO.File]::WriteAllText($precious, 'keep me')
        { Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null } | Should -Throw '*fix: choose an empty folder or remove it*'
        [System.IO.File]::ReadAllText($precious) | Should -Be 'keep me'
        Test-Path -LiteralPath $script:OldDir | Should -BeFalse
        Test-Path -LiteralPath $script:Staging | Should -BeFalse
        Should -Invoke Invoke-Tar -Times 0 -Exactly
        Should -Invoke Invoke-HuddleStop -Times 0 -Exactly
    }

    It 'refuses a folder whose only marker is an unrelated release-info.json and touches nothing' {
        New-Item -ItemType Directory -Path $script:AppPaths.InstallRoot | Out-Null
        $unrelated = Join-Path $script:AppPaths.InstallRoot 'release-info.json'
        [System.IO.File]::WriteAllText($unrelated, '{"other":"project"}')
        $precious = Join-Path $script:AppPaths.InstallRoot 'precious.txt'
        [System.IO.File]::WriteAllText($precious, 'keep me')
        { Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null } | Should -Throw '*fix: choose an empty folder or remove it*'
        [System.IO.File]::ReadAllText($precious) | Should -Be 'keep me'
        [System.IO.File]::ReadAllText($unrelated) | Should -Be '{"other":"project"}'
        Test-Path -LiteralPath $script:OldDir | Should -BeFalse
        Test-Path -LiteralPath $script:Staging | Should -BeFalse
        Should -Invoke Invoke-Tar -Times 0 -Exactly
    }

    It 'accepts a folder that holds release-info.json together with app\Huddle.App.exe' {
        New-Item -ItemType Directory -Path (Join-Path $script:AppPaths.InstallRoot 'app') -Force | Out-Null
        [System.IO.File]::WriteAllText($script:AppPaths.ExePath, 'old exe')
        [System.IO.File]::WriteAllText($script:AppPaths.ReleaseInfoPath, '{}')
        Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null | Should -BeTrue
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'new exe'
    }

    It 'accepts a folder that holds install-state.json alone' {
        New-Item -ItemType Directory -Path $script:AppPaths.InstallRoot | Out-Null
        Write-InstallState -Path $script:AppPaths.StatePath -State @{ version = '0.9.0' }
        Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null | Should -BeTrue
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'new exe'
    }

    It 'installs into an existing empty InstallRoot' {
        New-Item -ItemType Directory -Path $script:AppPaths.InstallRoot | Out-Null
        Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null | Should -BeTrue
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'new exe'
        Test-Path -LiteralPath $script:OldDir | Should -BeFalse
    }

    It 'refuses a marked InstallRoot that Test-SafeToDelete rejects and touches nothing' {
        New-OldInstall -Paths $script:AppPaths
        Mock Test-SafeToDelete { return $false }
        { Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null } | Should -Throw '*fix: choose an empty folder or remove it*'
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'old exe'
        Test-Path -LiteralPath $script:OldDir | Should -BeFalse
        Test-Path -LiteralPath $script:Staging | Should -BeFalse
    }

    It 'asks Test-SafeToDelete for at least two path segments, so a short root such as C:\Huddle can be installed and upgraded' {
        Mock Test-SafeToDelete { return $true }
        $null = Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null
        Should -Invoke Test-SafeToDelete -Times 1 -Exactly -ParameterFilter { $Path -eq $script:AppPaths.InstallRoot -and $MinSegments -eq 2 }
    }

    It 'refuses a sibling .old folder without a Huddle marker and does not delete it' {
        New-OldInstall -Paths $script:AppPaths
        New-Item -ItemType Directory -Path $script:OldDir | Out-Null
        $mine = Join-Path $script:OldDir 'mine.txt'
        [System.IO.File]::WriteAllText($mine, 'not yours')
        { Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null } | Should -Throw '*fix: choose an empty folder or remove it*'
        [System.IO.File]::ReadAllText($mine) | Should -Be 'not yours'
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'old exe'
        Test-Path -LiteralPath $script:Staging | Should -BeFalse
    }

    It 'refuses a sibling .staging folder without a Huddle marker and does not delete it' {
        New-OldInstall -Paths $script:AppPaths
        New-Item -ItemType Directory -Path $script:Staging | Out-Null
        $mine = Join-Path $script:Staging 'mine.txt'
        [System.IO.File]::WriteAllText($mine, 'not yours')
        { Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null } | Should -Throw '*fix: choose an empty folder or remove it*'
        [System.IO.File]::ReadAllText($mine) | Should -Be 'not yours'
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'old exe'
    }

    It 'with -Force reinstalls even when the state hash matches and the app host exists' {
        New-OldInstall -Paths $script:AppPaths
        $state = [pscustomobject]@{ appSha256 = $script:AppHash }
        Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $state -Force 6>$null | Should -BeTrue
        Should -Invoke Invoke-Tar -Times 1 -Exactly
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'new exe'
    }

    It 'restores the old folder when a previous run died between the two renames' {
        New-OldInstall -Paths $script:AppPaths
        Move-Item -LiteralPath $script:AppPaths.InstallRoot -Destination $script:OldDir
        Mock Move-Item { & $script:RealMoveItem @PesterBoundParameters }
        Mock Move-Item { throw 'simulated rename failure' } -ParameterFilter { $LiteralPath -eq $script:Staging }
        { Install-App -Paths $script:AppPaths -Archive $script:AppArchive -State $null 6>$null } | Should -Throw '*simulated rename failure*'
        [System.IO.File]::ReadAllText($script:AppPaths.ExePath) | Should -Be 'old exe'
        Test-Path -LiteralPath $script:OldDir | Should -BeFalse
    }
}

Describe 'Get-InstalledNodeVersion' {
    It 'returns the first line of node --version, trimmed' {
        $cmd = Join-Path $TestDrive 'fake-node-ok.cmd'
        [System.IO.File]::WriteAllText($cmd, "@echo off`r`necho v24.21.0`r`nexit /b 0`r`n")
        Get-InstalledNodeVersion -NodeExe $cmd | Should -Be 'v24.21.0'
    }

    It 'returns $null when the executable does not exist' {
        Get-InstalledNodeVersion -NodeExe (Join-Path $TestDrive 'no-such-node.exe') | Should -BeNullOrEmpty
    }

    It 'returns $null when node exits with a non-zero code' {
        $cmd = Join-Path $TestDrive 'fake-node-bad.cmd'
        [System.IO.File]::WriteAllText($cmd, "@echo off`r`necho v24.21.0`r`nexit /b 3`r`n")
        Get-InstalledNodeVersion -NodeExe $cmd | Should -BeNullOrEmpty
    }
}

Describe 'Install-Node' {
    BeforeAll {
        # A folder that plays nodejs.org/dist/vX: the Windows zip plus SHASUMS256.txt listing it.
        function New-NodeRelease {
            param([string]$Dir, [string]$Version = 'v24.21.0', [switch]$NoExe, [switch]$OmitFromSums)
            New-Item -ItemType Directory -Path $Dir -Force | Out-Null
            $wrapper = 'node-' + $Version + '-win-x64'
            $src = Join-Path $TestDrive ('nsrc-' + [guid]::NewGuid().ToString('N'))
            New-Item -ItemType Directory -Path (Join-Path $src "$wrapper\node_modules\npm\bin") -Force | Out-Null
            if (-not $NoExe) {
                [System.IO.File]::WriteAllText((Join-Path $src "$wrapper\node.exe"), ('node ' + $Version))
            }
            [System.IO.File]::WriteAllText((Join-Path $src "$wrapper\node_modules\npm\bin\npm-cli.js"), '// npm cli')
            $zip = Join-Path $Dir ($wrapper + '.zip')
            Compress-Archive -Path (Join-Path $src $wrapper) -DestinationPath $zip -Force
            $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
            $lines = @(('f' * 64) + '  node-' + $Version + '-darwin-arm64.tar.gz')
            if (-not $OmitFromSums) {
                $lines += ($hash + '  ' + $wrapper + '.zip')
            }
            [System.IO.File]::WriteAllText((Join-Path $Dir 'SHASUMS256.txt'), (($lines -join "`r`n") + "`r`n"))
            return $zip
        }

        function New-OldNode {
            param($Paths)
            New-Item -ItemType Directory -Path (Split-Path -Parent $Paths.NodeExe) -Force | Out-Null
            [System.IO.File]::WriteAllText($Paths.NodeExe, 'old node')
            [System.IO.File]::WriteAllText((Join-Path (Split-Path -Parent $Paths.NodeExe) 'old-only.txt'), 'old')
        }
    }

    BeforeEach {
        $script:NRoot = Join-Path $TestDrive ('node-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $script:NRoot | Out-Null
        $script:NPaths = Resolve-InstallPaths -InstallRoot (Join-Path $script:NRoot 'install') -DataRoot (Join-Path $script:NRoot 'data-root')
        $script:NSrc = Join-Path $script:NRoot 'dist'
        $script:NZip = New-NodeRelease -Dir $script:NSrc
        $script:NNodeDir = Split-Path -Parent $script:NPaths.NodeExe
        $script:NNpmCli = Join-Path $script:NNodeDir 'node_modules\npm\bin\npm-cli.js'
        $script:NState = [pscustomobject]@{ schema = '1'; nodeVersion = 'v24.21.0' }
        Mock Invoke-Tar { Expand-Archive -LiteralPath $Archive -DestinationPath $Destination -Force }
        Mock Stop-HuddleIfRunning { return $false }
        Mock Get-InstalledNodeVersion { return 'v24.21.0' }
    }

    It 'installs node.exe and the npm CLI under <InstallRoot>\node on a fresh machine' {
        $result = Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null -NodeBaseUrl $script:NSrc 6>$null
        @($result).Count | Should -Be 1
        $result | Should -BeTrue
        Test-Path -LiteralPath $script:NPaths.NodeExe -PathType Leaf | Should -BeTrue
        Test-Path -LiteralPath $script:NNpmCli -PathType Leaf | Should -BeTrue
    }

    It 'leaves no wrapper folder, staging folder or old folder behind' {
        $null = Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null -NodeBaseUrl $script:NSrc 6>$null
        Test-Path -LiteralPath (Join-Path $script:NNodeDir 'node-v24.21.0-win-x64') | Should -BeFalse
        Test-Path -LiteralPath (Join-Path $script:NPaths.InstallRoot 'node-v24.21.0-win-x64') | Should -BeFalse
        Test-Path -LiteralPath ($script:NNodeDir + '.staging') | Should -BeFalse
        Test-Path -LiteralPath ($script:NNodeDir + '.old') | Should -BeFalse
    }

    It 'prints an ok line for the node step' {
        $lines = Get-HostLines { Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null -NodeBaseUrl $script:NSrc }
        ($lines -join "`n") | Should -BeLike '*[[]ok] node*'
    }

    It 'accepts a version without the v prefix and still finds the v-prefixed archive' {
        $result = Install-Node -Paths $script:NPaths -NodeVersion '24.21.0' -State $null -NodeBaseUrl $script:NSrc 6>$null
        $result | Should -BeTrue
        Test-Path -LiteralPath $script:NPaths.NodeExe | Should -BeTrue
    }

    It 'is skipped when the state matches, the exe exists and node --version prints the pinned version' {
        New-OldNode -Paths $script:NPaths
        Mock Get-VerifiedAsset { throw 'must not download' }
        $lines = Get-HostLines { $script:NResult = Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $script:NState -NodeBaseUrl $script:NSrc }
        $script:NResult | Should -BeFalse
        ($lines -join "`n") | Should -BeLike '*[[]skip] node*'
        Should -Invoke Get-VerifiedAsset -Times 0
        Should -Invoke Stop-HuddleIfRunning -Times 0
        [System.IO.File]::ReadAllText($script:NPaths.NodeExe) | Should -Be 'old node'
    }

    It 'is skipped when the state has no v prefix but the version matches' {
        New-OldNode -Paths $script:NPaths
        Mock Get-VerifiedAsset { throw 'must not download' }
        $state = [pscustomobject]@{ nodeVersion = '24.21.0' }
        Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $state -NodeBaseUrl $script:NSrc 6>$null | Should -BeFalse
    }

    It 'is not skipped when the state matches but node.exe is missing' {
        $result = Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $script:NState -NodeBaseUrl $script:NSrc 6>$null
        $result | Should -BeTrue
        Test-Path -LiteralPath $script:NPaths.NodeExe | Should -BeTrue
    }

    It 'is not skipped when node --version cannot be read' {
        New-OldNode -Paths $script:NPaths
        Mock Get-InstalledNodeVersion { return $null }
        $result = Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $script:NState -NodeBaseUrl $script:NSrc 6>$null
        $result | Should -BeTrue
        [System.IO.File]::ReadAllText($script:NPaths.NodeExe) | Should -Be 'node v24.21.0'
    }

    It 'is not skipped when node --version prints a different version than the pinned one' {
        New-OldNode -Paths $script:NPaths
        Mock Get-InstalledNodeVersion { return 'v22.1.0' }
        Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $script:NState -NodeBaseUrl $script:NSrc 6>$null | Should -BeTrue
    }

    It 'replaces an older node and removes everything of the old folder' {
        New-OldNode -Paths $script:NPaths
        $old = [pscustomobject]@{ nodeVersion = 'v22.1.0' }
        $result = Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $old -NodeBaseUrl $script:NSrc 6>$null
        $result | Should -BeTrue
        [System.IO.File]::ReadAllText($script:NPaths.NodeExe) | Should -Be 'node v24.21.0'
        Test-Path -LiteralPath (Join-Path $script:NNodeDir 'old-only.txt') | Should -BeFalse
        Test-Path -LiteralPath ($script:NNodeDir + '.old') | Should -BeFalse
        Test-Path -LiteralPath ($script:NNodeDir + '.staging') | Should -BeFalse
    }

    It 'stops a running instance before replacing an existing node folder' {
        New-OldNode -Paths $script:NPaths
        $old = [pscustomobject]@{ nodeVersion = 'v22.1.0' }
        $null = Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $old -NodeBaseUrl $script:NSrc -Force 6>$null
        Should -Invoke Stop-HuddleIfRunning -Times 1 -ParameterFilter { $Force }
    }

    It 'uses the SHASUMS256.txt line of the zip as the expected hash and refuses a tampered zip' {
        New-OldNode -Paths $script:NPaths
        [System.IO.File]::WriteAllText($script:NZip, 'not the zip the sums list')
        { Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null -NodeBaseUrl $script:NSrc 6>$null } | Should -Throw '*Hash mismatch*'
        [System.IO.File]::ReadAllText($script:NPaths.NodeExe) | Should -Be 'old node'
    }

    It 'passes the SHASUMS256.txt hash of the zip to Get-VerifiedAsset' {
        Mock Get-VerifiedAsset { throw 'stop here' }
        $expected = (Get-FileHash -LiteralPath $script:NZip -Algorithm SHA256).Hash.ToLowerInvariant()
        { Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null -NodeBaseUrl $script:NSrc 6>$null } | Should -Throw '*stop here*'
        Should -Invoke Get-VerifiedAsset -Times 1 -ParameterFilter { $Name -eq 'node-v24.21.0-win-x64.zip' -and $ExpectedSha256 -eq $expected -and $CacheDir -eq $script:NPaths.CacheDir }
    }

    It 'throws a clear message when SHASUMS256.txt does not list the zip' {
        $null = New-NodeRelease -Dir $script:NSrc -OmitFromSums
        { Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null -NodeBaseUrl $script:NSrc 6>$null } | Should -Throw "*'node-v24.21.0-win-x64.zip' is not listed*"
    }

    It 'asks for the win-arm64 Node zip when the install is win-arm64' {
        $script:NPaths.Rid = 'win-arm64'
        { Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null -NodeBaseUrl $script:NSrc 6>$null } | Should -Throw "*'node-v24.21.0-win-arm64.zip' is not listed*"
    }

    It 'downloads SHASUMS256.txt and the zip from nodejs.org/dist/<version> by default' {
        Mock Invoke-Download { Copy-Item -LiteralPath (Join-Path $script:NSrc ($Url -replace '^.*/', '')) -Destination $OutFile -Force }
        $null = Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null 6>$null
        Should -Invoke Invoke-Download -Times 1 -ParameterFilter { $Url -eq 'https://nodejs.org/dist/v24.21.0/SHASUMS256.txt' }
        Should -Invoke Invoke-Download -Times 1 -ParameterFilter { $Url -eq 'https://nodejs.org/dist/v24.21.0/node-v24.21.0-win-x64.zip' }
        Test-Path -LiteralPath $script:NPaths.NodeExe | Should -BeTrue
    }

    It 'throws and leaves the previous node untouched when the archive has no node.exe' {
        New-OldNode -Paths $script:NPaths
        $null = New-NodeRelease -Dir $script:NSrc -NoExe
        { Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null -NodeBaseUrl $script:NSrc 6>$null } | Should -Throw '*node.exe*'
        [System.IO.File]::ReadAllText($script:NPaths.NodeExe) | Should -Be 'old node'
        Should -Invoke Stop-HuddleIfRunning -Times 0
        Test-Path -LiteralPath ($script:NNodeDir + '.staging') | Should -BeFalse
    }

    It 'restores the previous node when moving the new one into place fails' {
        New-OldNode -Paths $script:NPaths
        $script:RealMoveItem = Get-Command -Name Move-Item -CommandType Cmdlet
        Mock Move-Item { & $script:RealMoveItem @PesterBoundParameters }
        Mock Move-Item { throw 'simulated rename failure' } -ParameterFilter { $LiteralPath -like '*node-v24.21.0-win-x64' }
        { Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null -NodeBaseUrl $script:NSrc 6>$null } | Should -Throw '*simulated rename failure*'
        [System.IO.File]::ReadAllText($script:NPaths.NodeExe) | Should -Be 'old node'
        Test-Path -LiteralPath ($script:NNodeDir + '.old') | Should -BeFalse
        Test-Path -LiteralPath ($script:NNodeDir + '.staging') | Should -BeFalse
    }

    It 'does not write the install state itself' {
        $null = Install-Node -Paths $script:NPaths -NodeVersion 'v24.21.0' -State $null -NodeBaseUrl $script:NSrc 6>$null
        Test-Path -LiteralPath $script:NPaths.StatePath | Should -BeFalse
    }
}

Describe 'Invoke-NpmCi seam' {
    BeforeAll {
        # A fake node (a .cmd) that prints what the seam gave it, so the log shows cwd, PATH and arguments.
        function New-FakeNode {
            param([string]$Dir, [int]$ExitCode = 0)
            New-Item -ItemType Directory -Path $Dir -Force | Out-Null
            $cmd = Join-Path $Dir 'node.cmd'
            $text = "@echo off`r`necho CWD=%CD%`r`necho PATH=%PATH%`r`necho ARGS=%*`r`necho some-error 1>&2`r`nexit /b $ExitCode`r`n"
            [System.IO.File]::WriteAllText($cmd, $text)
            return $cmd
        }
    }

    BeforeEach {
        $script:SRoot = Join-Path $TestDrive ('npm-' + [guid]::NewGuid().ToString('N'))
        $script:SNodeDir = Join-Path $script:SRoot 'node'
        $script:SWork = Join-Path $script:SRoot 'tools\acp'
        New-Item -ItemType Directory -Path $script:SWork -Force | Out-Null
        $script:SLog = Join-Path $script:SRoot 'cache\npm-ci.log'
    }

    It 'runs the bundled npm-cli.js with node, the node dir first on PATH and the working directory set' {
        $node = New-FakeNode -Dir $script:SNodeDir
        $before = $env:PATH
        $code = Invoke-NpmCi -NodeExe $node -WorkingDirectory $script:SWork -LogPath $script:SLog
        $code | Should -Be 0
        $log = [System.IO.File]::ReadAllText($script:SLog)
        $log | Should -BeLike ('*CWD=' + $script:SWork + '*')
        $log | Should -BeLike ('*PATH=' + $script:SNodeDir + ';*')
        $log | Should -BeLike '*ARGS=*node_modules\npm\bin\npm-cli.js" ci --omit=dev --no-audit --no-fund*'
        $env:PATH | Should -Be $before
    }

    It 'writes the error stream to the log too and returns the exit code' {
        $node = New-FakeNode -Dir $script:SNodeDir -ExitCode 7
        $code = Invoke-NpmCi -NodeExe $node -WorkingDirectory $script:SWork -LogPath $script:SLog
        $code | Should -Be 7
        [System.IO.File]::ReadAllText($script:SLog) | Should -BeLike '*some-error*'
    }

    It 'creates the log folder and does not change the session location' {
        $node = New-FakeNode -Dir $script:SNodeDir
        $here = (Get-Location).Path
        $null = Invoke-NpmCi -NodeExe $node -WorkingDirectory $script:SWork -LogPath $script:SLog
        Test-Path -LiteralPath $script:SLog | Should -BeTrue
        (Get-Location).Path | Should -Be $here
    }
}

Describe 'Install-Adapter' {
    BeforeEach {
        $script:ARoot = Join-Path $TestDrive ('adapter-' + [guid]::NewGuid().ToString('N'))
        $script:APaths = Resolve-InstallPaths -InstallRoot (Join-Path $script:ARoot 'install') -DataRoot (Join-Path $script:ARoot 'data-root')
        $script:AAcp = Join-Path $script:APaths.InstallRoot 'tools\acp'
        $script:ALock = Join-Path $script:AAcp 'package-lock.json'
        New-Item -ItemType Directory -Path $script:AAcp -Force | Out-Null
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:APaths.NodeExe) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:APaths.NodeExe, 'node')
        [System.IO.File]::WriteAllText($script:ALock, '{"lockfileVersion":3}')
        $script:ALockHash = (Get-FileHash -LiteralPath $script:ALock -Algorithm SHA256).Hash.ToLowerInvariant()
        $script:AState = [pscustomobject]@{ schema = '1'; lockSha256 = $script:ALockHash }
        Mock Stop-HuddleIfRunning { return $false }
        # npm ci runs in the staged copy: the fake writes the adapter entry where it was told to work.
        Mock Invoke-NpmCi {
            $entry = Join-Path $WorkingDirectory 'node_modules\@agentclientprotocol\claude-agent-acp\dist\index.js'
            New-Item -ItemType Directory -Path (Split-Path -Parent $entry) -Force | Out-Null
            [System.IO.File]::WriteAllText($entry, '// adapter')
            return 0
        }
    }

    It 'runs npm ci in a staged copy next to tools\acp that holds the live package files, not in the live folder' {
        [System.IO.File]::WriteAllText((Join-Path $script:AAcp 'package.json'), '{"name":"live"}')
        Mock Invoke-NpmCi {
            $script:AStagedPackage = [System.IO.File]::ReadAllText((Join-Path $WorkingDirectory 'package.json'))
            $script:AStagedLock = [System.IO.File]::ReadAllText((Join-Path $WorkingDirectory 'package-lock.json'))
            $entry = Join-Path $WorkingDirectory 'node_modules\@agentclientprotocol\claude-agent-acp\dist\index.js'
            New-Item -ItemType Directory -Path (Split-Path -Parent $entry) -Force | Out-Null
            [System.IO.File]::WriteAllText($entry, '// adapter')
            return 0
        }
        $null = Install-Adapter -Paths $script:APaths -State $null 6>$null
        Should -Invoke Invoke-NpmCi -Times 1 -Exactly -ParameterFilter { $WorkingDirectory -eq ($script:AAcp + '.staging') }
        $script:AStagedPackage | Should -Be '{"name":"live"}'
        $script:AStagedLock | Should -Be '{"lockfileVersion":3}'
        Test-Path -LiteralPath ($script:AAcp + '.staging') | Should -BeFalse
        Test-Path -LiteralPath (Join-Path $script:AAcp 'node_modules.old') | Should -BeFalse
    }

    It 'replaces an existing node_modules with the staged one when npm ci succeeds' {
        $nodeModules = Join-Path $script:AAcp 'node_modules'
        New-Item -ItemType Directory -Path $nodeModules -Force | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $nodeModules 'marker.txt'), 'old')
        Install-Adapter -Paths $script:APaths -State $null 6>$null | Should -BeTrue
        Test-Path -LiteralPath (Join-Path $nodeModules 'marker.txt') | Should -BeFalse
        Test-Path -LiteralPath $script:APaths.AdapterEntry -PathType Leaf | Should -BeTrue
        Test-Path -LiteralPath (Join-Path $script:AAcp 'node_modules.old') | Should -BeFalse
        Test-Path -LiteralPath ($script:AAcp + '.staging') | Should -BeFalse
    }

    It 'leaves the previous node_modules untouched and removes the staging folder when npm ci exits non-zero' {
        $nodeModules = Join-Path $script:AAcp 'node_modules'
        New-Item -ItemType Directory -Path $nodeModules -Force | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $nodeModules 'marker.txt'), 'old')
        Mock Invoke-NpmCi {
            New-Item -ItemType Directory -Path (Join-Path $WorkingDirectory 'node_modules\half') -Force | Out-Null
            return 1
        }
        { Install-Adapter -Paths $script:APaths -State $null 6>$null } | Should -Throw '*npm ci failed*fix:*'
        [System.IO.File]::ReadAllText((Join-Path $nodeModules 'marker.txt')) | Should -Be 'old'
        Test-Path -LiteralPath (Join-Path $nodeModules 'half') | Should -BeFalse
        Test-Path -LiteralPath ($script:AAcp + '.staging') | Should -BeFalse
    }

    It 'leaves the previous node_modules untouched when the seam itself throws' {
        $nodeModules = Join-Path $script:AAcp 'node_modules'
        New-Item -ItemType Directory -Path $nodeModules -Force | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $nodeModules 'marker.txt'), 'old')
        Mock Invoke-NpmCi { throw 'proxy refused' }
        { Install-Adapter -Paths $script:APaths -State $null 6>$null } | Should -Throw '*proxy refused*'
        [System.IO.File]::ReadAllText((Join-Path $nodeModules 'marker.txt')) | Should -Be 'old'
        Test-Path -LiteralPath ($script:AAcp + '.staging') | Should -BeFalse
    }

    It 'leaves the previous node_modules untouched when the staged tree lacks the adapter entry' {
        $nodeModules = Join-Path $script:AAcp 'node_modules'
        New-Item -ItemType Directory -Path $nodeModules -Force | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $nodeModules 'marker.txt'), 'old')
        Mock Invoke-NpmCi { return 0 }
        { Install-Adapter -Paths $script:APaths -State $null 6>$null } | Should -Throw '*adapter entry not found*'
        [System.IO.File]::ReadAllText((Join-Path $nodeModules 'marker.txt')) | Should -Be 'old'
        Test-Path -LiteralPath ($script:AAcp + '.staging') | Should -BeFalse
    }

    It 'discards a stale staging folder from an interrupted run before it starts' {
        New-Item -ItemType Directory -Path ($script:AAcp + '.staging\node_modules\stale') -Force | Out-Null
        $null = Install-Adapter -Paths $script:APaths -State $null 6>$null
        Test-Path -LiteralPath (Join-Path $script:AAcp 'node_modules\stale') | Should -BeFalse
        Test-Path -LiteralPath $script:APaths.AdapterEntry -PathType Leaf | Should -BeTrue
    }

    It 'runs npm ci when there is no state and returns $true' {
        $result = Install-Adapter -Paths $script:APaths -State $null 6>$null
        @($result).Count | Should -Be 1
        $result | Should -BeTrue
        Should -Invoke Invoke-NpmCi -Times 1
        Test-Path -LiteralPath $script:APaths.AdapterEntry | Should -BeTrue
    }

    It 'runs npm ci when the lock hash differs from the state' {
        $state = [pscustomobject]@{ lockSha256 = ('0' * 64) }
        Install-Adapter -Paths $script:APaths -State $state 6>$null | Should -BeTrue
        Should -Invoke Invoke-NpmCi -Times 1
    }

    It 'is skipped when the lock hash matches and the entry file exists' {
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:APaths.AdapterEntry) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:APaths.AdapterEntry, '// adapter')
        $lines = Get-HostLines { $script:AResult = Install-Adapter -Paths $script:APaths -State $script:AState }
        $script:AResult | Should -BeFalse
        ($lines -join "`n") | Should -BeLike '*[[]skip] adapter*'
        Should -Invoke Invoke-NpmCi -Times 0
        Should -Invoke Stop-HuddleIfRunning -Times 0
    }

    It 'runs npm ci when the hash matches but the entry file is missing' {
        Install-Adapter -Paths $script:APaths -State $script:AState 6>$null | Should -BeTrue
        Should -Invoke Invoke-NpmCi -Times 1
    }

    It 'calls the seam with the bundled node, tools\acp.staging as the working directory and <Cache>\npm-ci.log' {
        $null = Install-Adapter -Paths $script:APaths -State $null 6>$null
        $log = Join-Path $script:APaths.CacheDir 'npm-ci.log'
        Should -Invoke Invoke-NpmCi -Times 1 -ParameterFilter {
            $NodeExe -eq $script:APaths.NodeExe -and $WorkingDirectory -eq ($script:AAcp + '.staging') -and $LogPath -eq $log
        }
    }

    It 'stops a running instance before it replaces the adapter' {
        $null = Install-Adapter -Paths $script:APaths -State $null -Force 6>$null
        Should -Invoke Stop-HuddleIfRunning -Times 1 -ParameterFilter { $Force }
    }

    It 'throws with the last 15 log lines and a proxy fix when npm exits non-zero' {
        Mock Invoke-NpmCi {
            $lines = 1..20 | ForEach-Object { 'npm line ' + $_ }
            New-Item -ItemType Directory -Path (Split-Path -Parent $LogPath) -Force | Out-Null
            [System.IO.File]::WriteAllText($LogPath, (($lines -join "`r`n") + "`r`n"))
            return 1
        }
        $message = ''
        try {
            $null = Install-Adapter -Paths $script:APaths -State $null 6>$null
        }
        catch {
            $message = $_.Exception.Message
        }
        $message | Should -BeLike '*npm ci*exit code 1*'
        $message | Should -BeLike '*npm line 20*'
        $message | Should -BeLike '*npm line 6*'
        $message | Should -Not -BeLike '*npm line 5*'
        $message | Should -BeLike '*fix:*proxy*'
        $message | Should -BeLike '*npm config set proxy*'
        $message | Should -BeLike '*HTTPS_PROXY*'
    }

    It 'throws about a missing log when npm failed without writing one' {
        Mock Invoke-NpmCi { return 1 }
        { Install-Adapter -Paths $script:APaths -State $null 6>$null } | Should -Throw '*fix:*'
    }

    It 'throws "adapter entry not found" when npm succeeds but the entry file is missing' {
        Mock Invoke-NpmCi { return 0 }
        { Install-Adapter -Paths $script:APaths -State $null 6>$null } | Should -Throw '*adapter entry not found*'
    }

    It 'throws when the bundled node is missing, without running npm' {
        Remove-Item -LiteralPath $script:APaths.NodeExe -Force
        { Install-Adapter -Paths $script:APaths -State $null 6>$null } | Should -Throw '*node*'
        Should -Invoke Invoke-NpmCi -Times 0
    }

    It 'throws when tools\acp\package-lock.json is missing' {
        Remove-Item -LiteralPath $script:ALock -Force
        { Install-Adapter -Paths $script:APaths -State $null 6>$null } | Should -Throw '*package-lock.json*'
        Should -Invoke Invoke-NpmCi -Times 0
    }

    It 'does not write the install state itself' {
        $null = Install-Adapter -Paths $script:APaths -State $null 6>$null
        Test-Path -LiteralPath $script:APaths.StatePath | Should -BeFalse
    }
}

Describe 'Get-LauncherContent' {
    BeforeAll {
        $testPaths = [pscustomobject]@{
            InstallRoot = 'C:\Program Files\Agency.Huddle'
            DataRoot    = 'C:\Users\test\AppData\Local\Agency.Huddle'
            ExePath     = 'C:\Program Files\Agency.Huddle\app\Huddle.App.exe'
            NodeExe     = 'C:\Program Files\Agency.Huddle\node\node.exe'
        }

        $testPathsWithSpaces = [pscustomobject]@{
            InstallRoot = 'C:\Program Files\My Company\Agency.Huddle'
            DataRoot    = 'C:\Users\test user\AppData\Local\Agency.Huddle'
            ExePath     = 'C:\Program Files\My Company\Agency.Huddle\app\Huddle.App.exe'
            NodeExe     = 'C:\Program Files\My Company\Agency.Huddle\node\node.exe'
        }
    }

    BeforeEach {
        # The data folder is compared with LOCALAPPDATA, so the tests pin it.
        $script:SavedLocalAppData = $env:LOCALAPPDATA
        $env:LOCALAPPDATA = 'C:\Users\test\AppData\Local'
    }

    AfterEach {
        $env:LOCALAPPDATA = $script:SavedLocalAppData
    }

    It 'returns a string with the required lines in order, paths under InstallRoot relative to the launcher and a data folder under LOCALAPPDATA through the variable' {
        $content = Get-LauncherContent -Paths $testPaths
        $lines = $content -split "`r`n"

        $lines[0] | Should -Be '@echo off'
        $lines[1] | Should -Be 'setlocal'
        $lines[2] | Should -Be 'set "Team__Desktop__Enabled=true"'
        $lines[3] | Should -Be 'set "Team__Acp__Enabled=true"'
        $lines[4] | Should -Be 'set "Team__Acp__Command=%~dp0node\node.exe"'
        $lines[5] | Should -Be 'set "Team__DataDir=%LOCALAPPDATA%\Agency.Huddle\data"'
        $lines[6] | Should -Be 'set "Team__PipeName=huddle-%USERNAME%"'
        $lines[7] | Should -Be 'set "ASPNETCORE_URLS=http://127.0.0.1:0"'
        $lines[8] | Should -Be 'set "ASPNETCORE_ENVIRONMENT=Production"'
        $lines[9] | Should -Be 'set "AllowedHosts=localhost;127.0.0.1"'
        $lines[10] | Should -Be 'set "PATH=%~dp0node;%PATH%"'
        $lines[11] | Should -Be 'cd /d "%~dp0app"'
        $lines[12] | Should -Be 'if /i "%~1"=="shortcut" goto :shortcut'
        $lines[13] | Should -Be '"%~dp0app\Huddle.App.exe" %*'
        $lines[14] | Should -Be 'exit /b %ERRORLEVEL%'
        $lines[15] | Should -Be ':shortcut'
        $lines[16] | Should -Be 'powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0huddle-shortcut.ps1" -InstallRoot "%~dp0."'
    }

    It 'compares the data folder with LOCALAPPDATA case-insensitively and on a folder boundary' {
        $env:LOCALAPPDATA = 'c:\users\TEST\appdata\local'
        $lines = (Get-LauncherContent -Paths $testPaths) -split "`r`n"
        $lines[5] | Should -Be 'set "Team__DataDir=%LOCALAPPDATA%\Agency.Huddle\data"'

        $env:LOCALAPPDATA = 'C:\Users\test\AppData\Loc'
        $lines = (Get-LauncherContent -Paths $testPaths) -split "`r`n"
        $lines[5] | Should -Be 'set "Team__DataDir=C:\Users\test\AppData\Local\Agency.Huddle\data"'
    }

    It 'keeps a data folder outside LOCALAPPDATA literal, including a space in the path' {
        $paths = [pscustomobject]@{
            InstallRoot = 'C:\Program Files\My Company\Agency.Huddle'
            DataRoot    = 'D:\My Data\Agency.Huddle'
            ExePath     = 'C:\Program Files\My Company\Agency.Huddle\app\Huddle.App.exe'
            NodeExe     = 'C:\Program Files\My Company\Agency.Huddle\node\node.exe'
        }
        $lines = (Get-LauncherContent -Paths $paths) -split "`r`n"
        $lines[4] | Should -Be 'set "Team__Acp__Command=%~dp0node\node.exe"'
        $lines[5] | Should -Be 'set "Team__DataDir=D:\My Data\Agency.Huddle\data"'
        $lines[10] | Should -Be 'set "PATH=%~dp0node;%PATH%"'
        $lines[11] | Should -Be 'cd /d "%~dp0app"'
        $lines[12] | Should -Be 'if /i "%~1"=="shortcut" goto :shortcut'
        $lines[13] | Should -Be '"%~dp0app\Huddle.App.exe" %*'
        $lines[14] | Should -Be 'exit /b %ERRORLEVEL%'
        $lines[15] | Should -Be ':shortcut'
        $lines[16] | Should -Be 'powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0huddle-shortcut.ps1" -InstallRoot "%~dp0."'
    }

    It 'writes a user name with a non-ASCII character as the launcher-relative and LOCALAPPDATA forms, so the text stays ASCII' {
        $user = 'Jos' + [char]0x00E9
        $env:LOCALAPPDATA = 'C:\Users\' + $user + '\AppData\Local'
        $paths = [pscustomobject]@{
            InstallRoot = $env:LOCALAPPDATA + '\Programs\Agency.Huddle'
            DataRoot    = $env:LOCALAPPDATA + '\Agency.Huddle'
            ExePath     = $env:LOCALAPPDATA + '\Programs\Agency.Huddle\app\Huddle.App.exe'
            NodeExe     = $env:LOCALAPPDATA + '\Programs\Agency.Huddle\node\node.exe'
        }
        $content = Get-LauncherContent -Paths $paths
        $lines = $content -split "`r`n"
        $lines[4] | Should -Be 'set "Team__Acp__Command=%~dp0node\node.exe"'
        $lines[5] | Should -Be 'set "Team__DataDir=%LOCALAPPDATA%\Agency.Huddle\data"'
        $lines[10] | Should -Be 'set "PATH=%~dp0node;%PATH%"'
        $lines[11] | Should -Be 'cd /d "%~dp0app"'
        $lines[12] | Should -Be 'if /i "%~1"=="shortcut" goto :shortcut'
        $lines[13] | Should -Be '"%~dp0app\Huddle.App.exe" %*'
        $lines[14] | Should -Be 'exit /b %ERRORLEVEL%'
        $lines[15] | Should -Be ':shortcut'
        $lines[16] | Should -Be 'powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0huddle-shortcut.ps1" -InstallRoot "%~dp0."'
        @($content.ToCharArray() | Where-Object { [int]$_ -gt 127 }).Count | Should -Be 0
    }

    It 'quotes paths containing spaces' {
        $content = Get-LauncherContent -Paths $testPathsWithSpaces
        $lines = $content -split "`r`n"

        # Expected lines for paths with spaces: no quotes INSIDE the set values
        $lines[4] | Should -Be 'set "Team__Acp__Command=%~dp0node\node.exe"'
        $lines[5] | Should -Be 'set "Team__DataDir=C:\Users\test user\AppData\Local\Agency.Huddle\data"'
        $lines[10] | Should -Be 'set "PATH=%~dp0node;%PATH%"'
        $lines[11] | Should -Be 'cd /d "%~dp0app"'
        $lines[12] | Should -Be 'if /i "%~1"=="shortcut" goto :shortcut'
        $lines[13] | Should -Be '"%~dp0app\Huddle.App.exe" %*'
        $lines[14] | Should -Be 'exit /b %ERRORLEVEL%'
        $lines[15] | Should -Be ':shortcut'
        $lines[16] | Should -Be 'powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0huddle-shortcut.ps1" -InstallRoot "%~dp0."'

        # Verify no set lines contain =" (which would indicate nested quotes)
        foreach ($line in $lines) {
            if ($line -match '^set "') {
                # Find the first = and check if there's a =" after it
                $afterFirstEq = $line -replace '^[^=]*=', ''
                $afterFirstEq | Should -Not -Match '="'
            }
        }
    }

    It 'uses CRLF line endings' {
        $content = Get-LauncherContent -Paths $testPaths
        $content | Should -Match "`r`n"
        $content | Should -Not -Match "[^`r]`n"
    }

    It 'contains only ASCII characters' {
        $content = Get-LauncherContent -Paths $testPaths
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($content)
        $bad = @($bytes | Where-Object { $_ -gt 127 })
        $bad.Count | Should -Be 0
    }

    It 'does not contain bare LF without CR' {
        $content = Get-LauncherContent -Paths $testPaths
        $content | Should -Not -Match "[^`r]`n"
    }
}

Describe 'Resolve-InstallPaths shortcut path' {
    It 'defaults to the Start menu Programs folder under APPDATA' {
        $paths = Resolve-InstallPaths
        $paths.ShortcutPath | Should -Be (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Agency Huddle.lnk')
    }

    It 'honours a ShortcutPath override' {
        $paths = Resolve-InstallPaths -InstallRoot 'C:\x\inst' -DataRoot 'C:\x\data' -ShortcutPath 'C:\x\menu\Agency Huddle.lnk'
        $paths.ShortcutPath | Should -Be 'C:\x\menu\Agency Huddle.lnk'
        $paths.LauncherPath | Should -Be 'C:\x\inst\huddle.cmd'
    }
}

Describe 'Install-Launcher' {
    BeforeEach {
        $script:LRoot = Join-Path $TestDrive ('launcher-' + [guid]::NewGuid().ToString('N'))
        $script:LPaths = Resolve-InstallPaths -InstallRoot (Join-Path $script:LRoot 'install dir') -DataRoot (Join-Path $script:LRoot 'data dir') -ShortcutPath (Join-Path $script:LRoot 'menu\Agency Huddle.lnk') -DesktopShortcutPath (Join-Path $script:LRoot 'desk\Agency Huddle.lnk')
        $script:LUserPath = ''
        $script:LShortcutTarget = $null
        $script:LStamp = [datetime]::new(2020, 1, 2, 3, 4, 5, [System.DateTimeKind]::Utc)
        New-Item -ItemType Directory -Path $script:LPaths.InstallRoot -Force | Out-Null
        Mock New-HuddleShortcut {
            New-Item -ItemType Directory -Path (Split-Path -Parent $Path) -Force | Out-Null
            [System.IO.File]::WriteAllText($Path, 'lnk')
            $script:LShortcutTarget = $Target
        }
        Mock Get-ShortcutTarget {
            if (Test-Path -LiteralPath $Path -PathType Leaf) {
                return $script:LShortcutTarget
            }

            return $null
        }
        Mock Get-UserPathValue { return $script:LUserPath }
        Mock Set-UserPathValue { $script:LUserPath = $Value }
    }

    It '-NoShellIntegration writes only huddle.cmd: no shortcut, no PATH entry, and the rerun is a no-op' {
        $lines = Get-HostLines { $script:LResult = Install-Launcher -Paths $script:LPaths -NoShellIntegration }
        @($script:LResult).Count | Should -Be 1
        $script:LResult | Should -BeTrue
        Test-Path -LiteralPath $script:LPaths.LauncherPath -PathType Leaf | Should -BeTrue
        Should -Invoke New-HuddleShortcut -Times 0 -Exactly
        Should -Invoke Set-UserPathValue -Times 0 -Exactly
        Should -Invoke Get-UserPathValue -Times 0 -Exactly
        Test-Path -LiteralPath $script:LPaths.ShortcutPath | Should -BeFalse
        $text = $lines -join "`n"
        $text | Should -BeLike '*[[]ok] launcher*'
        $text | Should -Not -BeLike '*] shortcut*'
        $text | Should -Not -BeLike '*] path*'
        $again = Get-HostLines { $script:LResult = Install-Launcher -Paths $script:LPaths -NoShellIntegration }
        ($again -join "`n") | Should -BeLike '*[[]skip] launcher*'
        $script:LResult | Should -BeFalse
    }

    It 'first run writes huddle.cmd, creates the shortcut, appends InstallRoot to the user PATH and returns $true' {
        $lines = Get-HostLines { $script:LResult = Install-Launcher -Paths $script:LPaths }
        @($script:LResult).Count | Should -Be 1
        $script:LResult | Should -BeTrue
        Test-Path -LiteralPath $script:LPaths.LauncherPath -PathType Leaf | Should -BeTrue
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly
        Should -Invoke Set-UserPathValue -Times 1 -Exactly
        $script:LUserPath | Should -Be $script:LPaths.InstallRoot
        $text = $lines -join "`n"
        $text | Should -BeLike '*[[]ok] launcher*'
        $text | Should -BeLike '*[[]ok] shortcut*'
        $text | Should -BeLike '*[[]ok] path*'
    }

    It 'writes the launcher as ASCII CRLF text that ends with a line break, byte for byte' {
        $null = Install-Launcher -Paths $script:LPaths 6>$null
        $expected = [System.Text.Encoding]::ASCII.GetBytes((Get-LauncherContent -Paths $script:LPaths) + "`r`n")
        $actual = [System.IO.File]::ReadAllBytes($script:LPaths.LauncherPath)
        [System.Convert]::ToBase64String($actual) | Should -Be ([System.Convert]::ToBase64String($expected))
    }

    It 'writes the exact launcher lines for paths that contain spaces' {
        $saved = $env:LOCALAPPDATA
        try {
            $env:LOCALAPPDATA = 'Z:\nowhere\local'
            $null = Install-Launcher -Paths $script:LPaths 6>$null
        }
        finally {
            $env:LOCALAPPDATA = $saved
        }

        $lines = [System.IO.File]::ReadAllText($script:LPaths.LauncherPath) -split "`r`n"
        $lines[4] | Should -Be 'set "Team__Acp__Command=%~dp0node\node.exe"'
        $lines[5] | Should -Be ('set "Team__DataDir=' + $script:LPaths.DataRoot + '\data"')
        $lines[10] | Should -Be 'set "PATH=%~dp0node;%PATH%"'
        $lines[11] | Should -Be 'cd /d "%~dp0app"'
        $lines[12] | Should -Be 'if /i "%~1"=="shortcut" goto :shortcut'
        $lines[13] | Should -Be '"%~dp0app\Huddle.App.exe" %*'
        $lines[14] | Should -Be 'exit /b %ERRORLEVEL%'
        $lines[15] | Should -Be ':shortcut'
        $lines[16] | Should -Be 'powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0huddle-shortcut.ps1" -InstallRoot "%~dp0."'
        $script:LPaths.InstallRoot | Should -BeLike '* *'
        $script:LPaths.DataRoot | Should -BeLike '* *'
    }

    It 'fails with the ASCII fix and writes nothing when a remaining path has a non-ASCII character' {
        $eAcute = [string][char]0x00E9
        $paths = Resolve-InstallPaths -InstallRoot (Join-Path $script:LRoot 'install dir') -DataRoot (Join-Path $script:LRoot ('data ' + $eAcute)) -ShortcutPath (Join-Path $script:LRoot 'menu\Agency Huddle.lnk') -DesktopShortcutPath (Join-Path $script:LRoot 'desk\Agency Huddle.lnk')
        $saved = $env:LOCALAPPDATA
        $message = ''
        try {
            $env:LOCALAPPDATA = 'Z:\nowhere\local'
            try {
                $null = Install-Launcher -Paths $paths 6>$null
            }
            catch {
                $message = $_.Exception.Message
            }
        }
        finally {
            $env:LOCALAPPDATA = $saved
        }

        $message | Should -BeLike '*fix: choose an install folder with only ASCII characters (-InstallRoot)*'
        Test-Path -LiteralPath $paths.LauncherPath | Should -BeFalse
        Should -Invoke New-HuddleShortcut -Times 0 -Exactly
        Should -Invoke Set-UserPathValue -Times 0 -Exactly
    }

    It 'a second run writes nothing, invokes no seam and reports [skip] for every entry point' {
        $null = Install-Launcher -Paths $script:LPaths 6>$null
        $item = Get-Item -LiteralPath $script:LPaths.LauncherPath
        $item.LastWriteTimeUtc = $script:LStamp
        $lines = Get-HostLines { $script:LResult = Install-Launcher -Paths $script:LPaths }
        $script:LResult | Should -BeFalse
        (Get-Item -LiteralPath $script:LPaths.LauncherPath).LastWriteTimeUtc | Should -Be $script:LStamp
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly
        Should -Invoke Set-UserPathValue -Times 1 -Exactly
        $text = $lines -join "`n"
        $text | Should -BeLike '*[[]skip] launcher*'
        $text | Should -BeLike '*[[]skip] shortcut*'
        $text | Should -BeLike '*[[]skip] path*'
        $text | Should -Not -BeLike '*[[]ok]*'
    }

    It 'rewrites a launcher whose text changed and leaves the shortcut and PATH alone' {
        $null = Install-Launcher -Paths $script:LPaths 6>$null
        [System.IO.File]::WriteAllText($script:LPaths.LauncherPath, "@echo off`r`nold`r`n")
        $lines = Get-HostLines { $script:LResult = Install-Launcher -Paths $script:LPaths }
        $script:LResult | Should -BeTrue
        $expected = [System.Text.Encoding]::ASCII.GetBytes((Get-LauncherContent -Paths $script:LPaths) + "`r`n")
        [System.Convert]::ToBase64String([System.IO.File]::ReadAllBytes($script:LPaths.LauncherPath)) | Should -Be ([System.Convert]::ToBase64String($expected))
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly
        Should -Invoke Set-UserPathValue -Times 1 -Exactly
        ($lines -join "`n") | Should -BeLike '*[[]ok] launcher*'
    }

    It 'creates the shortcut with the launcher as target, InstallRoot as working directory, a minimized window and the app icon' {
        $null = Install-Launcher -Paths $script:LPaths 6>$null
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly -ParameterFilter {
            $Path -eq $script:LPaths.ShortcutPath -and
            $Target -eq $script:LPaths.LauncherPath -and
            $WorkingDirectory -eq $script:LPaths.InstallRoot -and
            $WindowStyle -eq 7 -and
            $IconPath -eq $script:LPaths.ExePath
        }
    }

    It 'recreates a shortcut whose target is not this launcher' {
        $null = Install-Launcher -Paths $script:LPaths 6>$null
        $script:LShortcutTarget = 'C:\somewhere\else\huddle.cmd'
        Install-Launcher -Paths $script:LPaths 6>$null | Should -BeTrue
        Should -Invoke New-HuddleShortcut -Times 2 -Exactly
        Should -Invoke Set-UserPathValue -Times 1 -Exactly
    }

    It 'recreates a shortcut that was deleted' {
        $null = Install-Launcher -Paths $script:LPaths 6>$null
        Remove-Item -LiteralPath $script:LPaths.ShortcutPath -Force
        Install-Launcher -Paths $script:LPaths 6>$null | Should -BeTrue
        Should -Invoke New-HuddleShortcut -Times 2 -Exactly
    }

    It 'does not duplicate an InstallRoot already on the PATH (<Name>)' -ForEach @(
        @{ Name = 'same text'; Mode = 'same' }
        @{ Name = 'different case'; Mode = 'upper' }
        @{ Name = 'lower case'; Mode = 'lower' }
        @{ Name = 'trailing backslash'; Mode = 'slash' }
        @{ Name = 'trailing backslash and different case'; Mode = 'upperslash' }
    ) {
        $root = $script:LPaths.InstallRoot
        $entry = switch ($Mode) {
            'upper' { $root.ToUpperInvariant() }
            'lower' { $root.ToLowerInvariant() }
            'slash' { $root + '\' }
            'upperslash' { $root.ToUpperInvariant() + '\' }
            default { $root }
        }
        $script:LUserPath = 'C:\Windows;' + $entry + ';C:\Tools'
        $null = Install-Launcher -Paths $script:LPaths 6>$null
        Should -Invoke Set-UserPathValue -Times 0 -Exactly
        $script:LUserPath | Should -Be ('C:\Windows;' + $entry + ';C:\Tools')
    }

    It 'appends InstallRoot after the existing PATH entries (<Name>)' -ForEach @(
        @{ Name = 'plain'; Existing = 'C:\Windows;C:\Tools'; Prefix = 'C:\Windows;C:\Tools;' }
        @{ Name = 'trailing semicolon'; Existing = 'C:\Windows;'; Prefix = 'C:\Windows;' }
        @{ Name = 'a similar but different folder'; Existing = 'C:\Windows;{0}-other'; Prefix = 'C:\Windows;{0}-other;' }
        @{ Name = 'empty'; Existing = ''; Prefix = '' }
        @{ Name = 'null'; Existing = $null; Prefix = '' }
    ) {
        $root = $script:LPaths.InstallRoot
        $script:LUserPath = if ($null -eq $Existing) { $null } else { $Existing -f $root }
        $null = Install-Launcher -Paths $script:LPaths 6>$null
        Should -Invoke Set-UserPathValue -Times 1 -Exactly
        $script:LUserPath | Should -Be (($Prefix -f $root) + $root)
    }

    It 'creates InstallRoot when it does not exist yet' {
        Remove-Item -LiteralPath $script:LPaths.InstallRoot -Recurse -Force
        Install-Launcher -Paths $script:LPaths 6>$null | Should -BeTrue
        Test-Path -LiteralPath $script:LPaths.LauncherPath -PathType Leaf | Should -BeTrue
    }
}

Describe 'Desktop shortcut' {
    BeforeEach {
        $script:DRoot = Join-Path $TestDrive ('desktop-' + [guid]::NewGuid().ToString('N'))
        $script:DPaths = Resolve-InstallPaths -InstallRoot (Join-Path $script:DRoot 'install dir') -DataRoot (Join-Path $script:DRoot 'data dir') -ShortcutPath (Join-Path $script:DRoot 'menu\Agency Huddle.lnk') -DesktopShortcutPath (Join-Path $script:DRoot 'desk top\Agency Huddle.lnk')
        $script:DLinks = @{}
        $script:DInteractive = $false
        $script:DAnswer = $true
        $script:DAsked = [System.Collections.Generic.List[string]]::new()
        Mock New-HuddleShortcut { $script:DLinks[$Path] = $Target }
        Mock Get-ShortcutTarget { return $script:DLinks[$Path] }
        Mock Test-InteractiveSession { return $script:DInteractive }
        Mock Read-HuddleYesNo {
            $script:DAsked.Add($Question)
            return $script:DAnswer
        }
    }

    # An explicit yes makes the shortcut at the Desktop path, with the same target, folder, icon and window as the Start menu one, and never asks.
    It 'explicit yes creates the shortcut at the Desktop path without asking' {
        $script:DInteractive = $true
        $lines = Get-HostLines { $script:DResult = Install-DesktopShortcut -Paths $script:DPaths -Explicit 'yes' }
        $script:DResult.Answer | Should -Be 'yes'
        $script:DResult.Present | Should -BeTrue
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly -ParameterFilter {
            $Path -eq $script:DPaths.DesktopShortcutPath -and
            $Target -eq $script:DPaths.LauncherPath -and
            $WorkingDirectory -eq $script:DPaths.InstallRoot -and
            $WindowStyle -eq 7 -and
            $IconPath -eq $script:DPaths.ExePath
        }
        Should -Invoke Read-HuddleYesNo -Times 0 -Exactly
        ($lines -join "`n") | Should -BeLike '*[[]ok] desktop shortcut*'
    }

    # An explicit no makes nothing and does not ask, even at a console.
    It 'explicit no creates no shortcut and does not ask' {
        $script:DInteractive = $true
        $lines = Get-HostLines { $script:DResult = Install-DesktopShortcut -Paths $script:DPaths -Explicit 'no' }
        $script:DResult.Answer | Should -Be 'no'
        $script:DResult.Present | Should -BeFalse
        Should -Invoke New-HuddleShortcut -Times 0 -Exactly
        Should -Invoke Read-HuddleYesNo -Times 0 -Exactly
        ($lines -join "`n") | Should -BeLike '*[[]skip] desktop shortcut*'
    }

    # With no explicit choice and nobody at the console, nothing is created, nothing is asked, and nothing is stored.
    It 'not interactive with no choice creates nothing, never asks and stores no answer' {
        $script:DInteractive = $false
        $null = Get-HostLines { $script:DResult = Install-DesktopShortcut -Paths $script:DPaths }
        $script:DResult.Answer | Should -Be ''
        $script:DResult.Present | Should -BeFalse
        Should -Invoke New-HuddleShortcut -Times 0 -Exactly
        Should -Invoke Read-HuddleYesNo -Times 0 -Exactly
    }

    # At a console the question is asked once, with the agreed wording, and a yes creates the shortcut.
    It 'interactive yes asks the exact question and creates the shortcut' {
        $script:DInteractive = $true
        $script:DAnswer = $true
        $null = Get-HostLines { $script:DResult = Install-DesktopShortcut -Paths $script:DPaths }
        $script:DAsked.Count | Should -Be 1
        $script:DAsked[0] | Should -BeExactly 'Put an Agency Huddle shortcut on your Desktop so you can start it next time? [Y/n]'
        $script:DResult.Answer | Should -Be 'yes'
        $script:DLinks[$script:DPaths.DesktopShortcutPath] | Should -Be $script:DPaths.LauncherPath
    }

    # A no at the prompt makes nothing, and the no is returned so it can be remembered.
    It 'interactive no creates nothing and returns no' {
        $script:DInteractive = $true
        $script:DAnswer = $false
        $null = Get-HostLines { $script:DResult = Install-DesktopShortcut -Paths $script:DPaths }
        $script:DResult.Answer | Should -Be 'no'
        Should -Invoke New-HuddleShortcut -Times 0 -Exactly
    }

    # A stored answer is final unless a switch overrides it: no question is asked again.
    It 'a stored <Stored> is not asked again, even at a console' -ForEach @(
        @{ Stored = 'yes'; Creates = 1 }
        @{ Stored = 'no'; Creates = 0 }
    ) {
        $script:DInteractive = $true
        $null = Get-HostLines { $script:DResult = Install-DesktopShortcut -Paths $script:DPaths -Stored $Stored }
        Should -Invoke Read-HuddleYesNo -Times 0 -Exactly
        Should -Invoke New-HuddleShortcut -Times $Creates -Exactly
        $script:DResult.Answer | Should -Be $Stored
    }

    # A stored yes repairs a deleted shortcut and a shortcut that points somewhere else, and leaves a good one alone.
    It 'a stored yes repairs a missing or foreign shortcut and leaves a correct one' {
        $null = Get-HostLines { $null = Install-DesktopShortcut -Paths $script:DPaths -Stored 'yes' }
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly
        $lines = Get-HostLines { $script:DResult = Install-DesktopShortcut -Paths $script:DPaths -Stored 'yes' }
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly
        $script:DResult.Present | Should -BeTrue
        ($lines -join "`n") | Should -BeLike '*[[]skip] desktop shortcut*up to date*'
        $script:DLinks[$script:DPaths.DesktopShortcutPath] = 'C:\elsewhere\huddle.cmd'
        $null = Get-HostLines { $null = Install-DesktopShortcut -Paths $script:DPaths -Stored 'yes' }
        Should -Invoke New-HuddleShortcut -Times 2 -Exactly
        $script:DLinks[$script:DPaths.DesktopShortcutPath] | Should -Be $script:DPaths.LauncherPath
    }

    # A switch beats the stored answer in both directions.
    It 'an explicit <Explicit> beats a stored <Stored>' -ForEach @(
        @{ Explicit = 'yes'; Stored = 'no'; Creates = 1 }
        @{ Explicit = 'no'; Stored = 'yes'; Creates = 0 }
    ) {
        $null = Get-HostLines { $script:DResult = Install-DesktopShortcut -Paths $script:DPaths -Explicit $Explicit -Stored $Stored }
        $script:DResult.Answer | Should -Be $Explicit
        Should -Invoke New-HuddleShortcut -Times $Creates -Exactly
    }

    # A Desktop that cannot be written to is a [skip] line, never a failed install.
    It 'a shortcut that cannot be created does not throw and reports not present' {
        Mock New-HuddleShortcut { throw 'Desktop is read-only' }
        $lines = Get-HostLines { $script:DResult = Install-DesktopShortcut -Paths $script:DPaths -Explicit 'yes' }
        $script:DResult.Present | Should -BeFalse
        ($lines -join "`n") | Should -BeLike '*[[]skip] desktop shortcut*Desktop is read-only*'
    }

    # The path comes from Windows, so a OneDrive-redirected Desktop is honoured; the profile folder is never used.
    It 'Resolve-InstallPaths builds the Desktop path from the folder Windows reports' {
        Mock Get-DesktopFolder { return 'D:\OneDrive\Desktop' }
        (Resolve-InstallPaths -InstallRoot 'C:\x\inst' -DataRoot 'C:\x\data').DesktopShortcutPath | Should -Be 'D:\OneDrive\Desktop\Agency Huddle.lnk'
        (Resolve-InstallPaths -InstallRoot 'C:\x\inst' -DataRoot 'C:\x\data' -DesktopShortcutPath 'C:\t\d.lnk').DesktopShortcutPath | Should -Be 'C:\t\d.lnk'
    }

}

Describe 'Desktop shortcut console, options and wording' {
    # The seam reads the console: Enter and y/yes are yes, n/no are no, other text asks once more and then means no.
    It 'Read-HuddleYesNo answers <Name>' -ForEach @(
        @{ Name = 'Enter'; Replies = @(''); Expected = $true; Reads = 1 }
        @{ Name = 'y'; Replies = @('y'); Expected = $true; Reads = 1 }
        @{ Name = 'YES'; Replies = @(' YES '); Expected = $true; Reads = 1 }
        @{ Name = 'n'; Replies = @('n'); Expected = $false; Reads = 1 }
        @{ Name = 'No'; Replies = @('No'); Expected = $false; Reads = 1 }
        @{ Name = 'junk then y'; Replies = @('maybe', 'y'); Expected = $true; Reads = 2 }
        @{ Name = 'junk twice'; Replies = @('maybe', 'what'); Expected = $false; Reads = 2 }
    ) {
        $script:RHReplies = [System.Collections.Generic.Queue[string]]::new([string[]]$Replies)
        Mock Read-Host { return $script:RHReplies.Dequeue() }
        Read-HuddleYesNo -Question 'q' | Should -Be $Expected
        Should -Invoke Read-Host -Times $Reads -Exactly
    }

    # A console that cannot be read counts as no instead of failing the install.
    It 'Read-HuddleYesNo returns false when the console cannot be read' {
        Mock Read-Host { throw 'no console' }
        Read-HuddleYesNo -Question 'q' | Should -BeFalse
    }

    # The switch and the environment variable give a three-way choice; -NoDesktopShortcut wins over -DesktopShortcut.
    It 'Resolve-Options maps the switches and HUDDLE_DESKTOP_SHORTCUT to <Expected> (<Name>)' -ForEach @(
        @{ Name = 'nothing given'; Bound = @{}; Env = $null; Expected = '' }
        @{ Name = 'switch yes'; Bound = @{ DesktopShortcut = [switch]::new($true) }; Env = $null; Expected = 'yes' }
        @{ Name = 'switch no'; Bound = @{ NoDesktopShortcut = [switch]::new($true) }; Env = $null; Expected = 'no' }
        @{ Name = 'both switches'; Bound = @{ DesktopShortcut = [switch]::new($true); NoDesktopShortcut = [switch]::new($true) }; Env = $null; Expected = 'no' }
        @{ Name = 'env 1'; Bound = @{}; Env = '1'; Expected = 'yes' }
        @{ Name = 'env 0'; Bound = @{}; Env = '0'; Expected = 'no' }
        @{ Name = 'env false'; Bound = @{}; Env = 'false'; Expected = '' }
        @{ Name = 'env no'; Bound = @{}; Env = 'no'; Expected = '' }
        @{ Name = 'env off'; Bound = @{}; Env = 'off'; Expected = '' }
        @{ Name = 'env N'; Bound = @{}; Env = 'N'; Expected = '' }
        @{ Name = 'env maybe'; Bound = @{}; Env = 'maybe'; Expected = '' }
        @{ Name = 'env empty'; Bound = @{}; Env = ''; Expected = '' }
        @{ Name = 'switch yes beats env 0'; Bound = @{ DesktopShortcut = [switch]::new($true) }; Env = '0'; Expected = 'yes' }
        @{ Name = 'switch no beats env 1'; Bound = @{ NoDesktopShortcut = [switch]::new($true) }; Env = '1'; Expected = 'no' }
    ) {
        $saved = $env:HUDDLE_DESKTOP_SHORTCUT
        try {
            $env:HUDDLE_DESKTOP_SHORTCUT = $Env
            (Resolve-Options -Bound $Bound).DesktopShortcut | Should -BeExactly $Expected
        }
        finally {
            $env:HUDDLE_DESKTOP_SHORTCUT = $saved
        }
    }

    # The closing note always says how to start and stop, and names the Desktop icon only when there is one.
    It 'Show-StartHint says <Name>' -ForEach @(
        @{ Name = 'Start menu only'; Desktop = $false; Expected = 'Next time, to start Agency Huddle: open the Start menu and choose Agency Huddle.' }
        @{ Name = 'Start menu and Desktop'; Desktop = $true; Expected = 'Next time, to start Agency Huddle: open the Start menu and choose Agency Huddle (or use the icon on your Desktop).' }
    ) {
        $lines = Get-HostLines { Show-StartHint -DesktopShortcut $Desktop }
        $lines.Count | Should -Be 2
        $lines[0] | Should -BeExactly $Expected
        $lines[1] | Should -BeExactly 'Closing the browser tab does not stop it. To stop it, run: huddle stop'
    }
}

Describe 'huddle shortcut command' {
    BeforeEach {
        $script:CRoot = Join-Path $TestDrive ('cmd-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $script:CRoot | Out-Null
        $script:CDesk = Join-Path $script:CRoot 'desk top'
        $script:CLink = Join-Path $script:CDesk 'Agency Huddle.lnk'
        $script:CLinks = @{}
        Write-InstallState -Path (Join-Path $script:CRoot 'install-state.json') -State @{ version = '1.2.3'; rid = 'win-x64' }
        Mock Get-DesktopFolder { return $script:CDesk }
        Mock New-HuddleShortcut { $script:CLinks[$Path] = $Target }
        Mock Get-ShortcutTarget { return $script:CLinks[$Path] }
    }

    # Creating it on demand uses the Desktop folder Windows reports and the same target and icon as the install-time shortcut, says so, and records yes.
    It 'creates the Desktop shortcut, says so and records yes in install-state.json' {
        $lines = Get-HostLines { $script:CCode = Invoke-DesktopShortcutCommand -InstallRoot ($script:CRoot + '\.') }
        $script:CCode | Should -Be 0
        ($lines -join "`n") | Should -BeExactly 'Desktop shortcut created.'
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly -ParameterFilter {
            $Path -eq $script:CLink -and
            $Target -eq (Join-Path $script:CRoot 'huddle.cmd') -and
            $WorkingDirectory -eq $script:CRoot -and
            $IconPath -eq (Join-Path $script:CRoot 'app\Huddle.App.exe')
        }
        $state = Read-InstallState -Path (Join-Path $script:CRoot 'install-state.json')
        $state.desktopShortcut | Should -Be 'yes'
        $state.version | Should -Be '1.2.3'
    }

    # A second run changes nothing and says the shortcut is already there.
    It 'a second run is a no-op that says the shortcut is already there' {
        $null = Get-HostLines { $null = Invoke-DesktopShortcutCommand -InstallRoot $script:CRoot }
        $lines = Get-HostLines { $script:CCode = Invoke-DesktopShortcutCommand -InstallRoot $script:CRoot }
        $script:CCode | Should -Be 0
        ($lines -join "`n") | Should -BeExactly 'The Desktop shortcut is already there.'
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly
    }

    # A shortcut that points at some other launcher is replaced, not trusted.
    It 'replaces a shortcut that points somewhere else' {
        $script:CLinks[$script:CLink] = 'C:\elsewhere\huddle.cmd'
        $lines = Get-HostLines { $script:CCode = Invoke-DesktopShortcutCommand -InstallRoot $script:CRoot }
        ($lines -join "`n") | Should -BeExactly 'Desktop shortcut created.'
        $script:CLinks[$script:CLink] | Should -Be (Join-Path $script:CRoot 'huddle.cmd')
    }

    # A failure is reported with a non-zero exit code and never thrown at the person.
    It 'returns 1 and does not throw when the shortcut cannot be made' {
        Mock New-HuddleShortcut { throw 'read-only' }
        $lines = Get-HostLines { $script:CCode = Invoke-DesktopShortcutCommand -InstallRoot $script:CRoot }
        $script:CCode | Should -Be 1
        ($lines -join "`n") | Should -BeLike 'Could not create the Desktop shortcut*'
    }

    # The generated script is what the launcher runs: it must parse on Windows PowerShell 5.1 and carry the whole command.
    It 'Install-Launcher writes huddle-shortcut.ps1 and it parses on Windows PowerShell 5.1' -Skip:$script:NoPs51 {
        $paths = Resolve-InstallPaths -InstallRoot (Join-Path $script:CRoot 'inst') -DataRoot (Join-Path $script:CRoot 'data') -ShortcutPath (Join-Path $script:CRoot 'menu\a.lnk') -DesktopShortcutPath $script:CLink
        $null = Install-Launcher -Paths $paths -NoShellIntegration 6>$null
        $text = [System.IO.File]::ReadAllText($paths.ShortcutScriptPath)
        $text | Should -BeLike '*function Invoke-DesktopShortcutCommand*'
        $text | Should -BeLike '*function Install-DesktopShortcut*'
        $quoted = $paths.ShortcutScriptPath.Replace("'", "''")
        $command = "`$t = `$null; `$e = `$null; [void][System.Management.Automation.Language.Parser]::ParseFile('$quoted', [ref]`$t, [ref]`$e); `$e | ForEach-Object { 'line ' + `$_.Extent.StartLineNumber + ': ' + `$_.Message }"
        (& $Ps51Path -NoProfile -Command $command) | Should -BeNullOrEmpty
    }
}

Describe 'User PATH registry handling' {
    BeforeEach {
        $script:RegRaw = $null
        $script:RegWritten = $null
        $script:RegKind = $null
        Mock Get-UserPathRegistryValue { return $script:RegRaw }
        Mock Set-UserPathRegistryValue { $script:RegWritten = $Value; $script:RegKind = $Kind }
        Mock Send-EnvironmentChange { }
    }

    It 'Set-UserPathValue writes the value as ExpandString and then broadcasts the change' {
        Set-UserPathValue -Value '%USERPROFILE%\bin;C:\Tools'
        $script:RegWritten | Should -Be '%USERPROFILE%\bin;C:\Tools'
        $script:RegKind | Should -Be ([Microsoft.Win32.RegistryValueKind]::ExpandString)
        Should -Invoke Set-UserPathRegistryValue -Times 1 -Exactly
        Should -Invoke Send-EnvironmentChange -Times 1 -Exactly
    }

    It 'Get-UserPathValue returns what the registry seam read, unexpanded' {
        $script:RegRaw = '%USERPROFILE%\bin;C:\Tools'
        Get-UserPathValue | Should -Be '%USERPROFILE%\bin;C:\Tools'
    }

    It 'Install-Launcher keeps an unexpanded entry verbatim when it appends InstallRoot' {
        $root = Join-Path $TestDrive ('pathreg-' + [guid]::NewGuid().ToString('N'))
        $paths = Resolve-InstallPaths -InstallRoot (Join-Path $root 'install') -DataRoot (Join-Path $root 'data') -ShortcutPath (Join-Path $root 'menu\Agency Huddle.lnk') -DesktopShortcutPath (Join-Path $root 'desk\Agency Huddle.lnk')
        New-Item -ItemType Directory -Path $paths.InstallRoot -Force | Out-Null
        Mock New-HuddleShortcut { }
        Mock Get-ShortcutTarget { return $null }
        $script:RegRaw = '%USERPROFILE%\bin;%SystemRoot%\system32'
        $null = Install-Launcher -Paths $paths 6>$null
        $script:RegWritten | Should -Be ('%USERPROFILE%\bin;%SystemRoot%\system32;' + $paths.InstallRoot)
        $script:RegKind | Should -Be ([Microsoft.Win32.RegistryValueKind]::ExpandString)
        Should -Invoke Send-EnvironmentChange -Times 1 -Exactly
    }

    It 'Install-Launcher recognises InstallRoot written with a variable and does not add it twice' {
        $root = Join-Path $TestDrive ('pathvar-' + [guid]::NewGuid().ToString('N'))
        $paths = Resolve-InstallPaths -InstallRoot (Join-Path $root 'install') -DataRoot (Join-Path $root 'data') -ShortcutPath (Join-Path $root 'menu\Agency Huddle.lnk') -DesktopShortcutPath (Join-Path $root 'desk\Agency Huddle.lnk')
        New-Item -ItemType Directory -Path $paths.InstallRoot -Force | Out-Null
        Mock New-HuddleShortcut { }
        Mock Get-ShortcutTarget { return $null }
        $env:HUDDLE_TEST_ROOT = $root
        try {
            $script:RegRaw = 'C:\Tools;%HUDDLE_TEST_ROOT%\install\'
            $null = Install-Launcher -Paths $paths 6>$null
        }
        finally {
            Remove-Item Env:HUDDLE_TEST_ROOT -ErrorAction SilentlyContinue
        }

        Should -Invoke Set-UserPathRegistryValue -Times 0 -Exactly
    }

    It 'Test-PathEntryMatch expands variables on both sides before it compares' {
        Test-PathEntryMatch -Entry '%USERPROFILE%\bin' -Folder (Join-Path $env:USERPROFILE 'bin') | Should -BeTrue
        Test-PathEntryMatch -Entry (Join-Path $env:USERPROFILE 'BIN\') -Folder '%USERPROFILE%\bin' | Should -BeTrue
        Test-PathEntryMatch -Entry '%USERPROFILE%\bin' -Folder '%USERPROFILE%\other' | Should -BeFalse
    }

    It 'Send-EnvironmentChange never throws, even when the native call cannot be compiled' {
        Mock Add-Type { throw 'cannot compile' }
        { Send-EnvironmentChange } | Should -Not -Throw
    }

    It 'the registry seams exist with the documented parameters' {
        (Get-Command Get-UserPathRegistryValue).Parameters.Count | Should -BeGreaterThan 0
        (Get-Command Set-UserPathRegistryValue).Parameters.Keys | Should -Contain 'Value'
        (Get-Command Set-UserPathRegistryValue).Parameters.Keys | Should -Contain 'Kind'
        (Get-Command Send-EnvironmentChange).Parameters.Count | Should -BeGreaterThan 0
    }
}

Describe 'Launcher and uninstall seams' {
    It 'Get-UserPathValue and Set-UserPathValue exist with the documented parameters' {
        (Get-Command Get-UserPathValue).Parameters.Count | Should -BeGreaterThan 0
        (Get-Command Set-UserPathValue).Parameters.Keys | Should -Contain 'Value'
    }

    It 'New-HuddleShortcut and Get-ShortcutTarget round-trip a shortcut inside TestDrive' -Skip:(-not $IsWindows) {
        $lnk = Join-Path $TestDrive 'seam menu\Agency Huddle.lnk'
        $target = Join-Path $TestDrive 'seam install\huddle.cmd'
        $work = Join-Path $TestDrive 'seam install'
        $icon = Join-Path $TestDrive 'seam install\app\Huddle.App.exe'
        New-HuddleShortcut -Path $lnk -Target $target -WorkingDirectory $work -WindowStyle 7 -IconPath $icon
        Test-Path -LiteralPath $lnk -PathType Leaf | Should -BeTrue
        Get-ShortcutTarget -Path $lnk | Should -Be $target
        $shell = New-Object -ComObject WScript.Shell
        try {
            $link = $shell.CreateShortcut($lnk)
            $link.WindowStyle | Should -Be 7
            $link.WorkingDirectory | Should -Be $work
            $link.IconLocation | Should -BeLike ($icon + '*')
        }
        finally {
            [void][System.Runtime.InteropServices.Marshal]::ReleaseComObject($shell)
        }
    }

    It 'Get-ShortcutTarget returns $null for a missing shortcut' {
        Get-ShortcutTarget -Path (Join-Path $TestDrive 'no such shortcut.lnk') | Should -BeNullOrEmpty
    }
}

Describe 'Test-SafeToDelete' {
    BeforeAll {
        # Runs a block with USERPROFILE pointing somewhere else and always restores it.
        function Invoke-WithUserProfile {
            param([string]$Value, [scriptblock]$Block)
            $saved = $env:USERPROFILE
            try {
                $env:USERPROFILE = $Value
                & $Block
            }
            finally {
                $env:USERPROFILE = $saved
            }
        }
    }

    It 'refuses <Path> (<Why>)' -ForEach @(
        @{ Path = 'C:\'; Why = 'drive root' }
        @{ Path = 'C:/'; Why = 'drive root with a forward slash' }
        @{ Path = 'c:\'; Why = 'lower-case drive root' }
        @{ Path = '\\server\share'; Why = 'UNC share root' }
        @{ Path = '\\server\share\'; Why = 'UNC share root with a trailing backslash' }
        @{ Path = 'C:\one'; Why = 'two segments' }
        @{ Path = 'C:\one\'; Why = 'two segments with a trailing backslash' }
        @{ Path = 'C:\one\two\..'; Why = 'resolves to two segments' }
        @{ Path = 'C:\one\two\..\..'; Why = 'resolves to the drive root' }
        @{ Path = ''; Why = 'empty' }
        @{ Path = '   '; Why = 'blank' }
        @{ Path = 'C:\one\*\three'; Why = 'wildcard star' }
        @{ Path = 'C:\one\two\th?ee'; Why = 'wildcard question mark' }
    ) {
        Test-SafeToDelete -Path $Path | Should -BeFalse
    }

    It 'accepts a two-segment root such as C:\Huddle only with -MinSegments 2 (the install step), and the default still refuses it' {
        Test-SafeToDelete -Path 'C:\Huddle' -MinSegments 2 | Should -BeTrue
        Test-SafeToDelete -Path 'C:\Huddle\' -MinSegments 2 | Should -BeTrue
        Test-SafeToDelete -Path 'C:\Huddle' | Should -BeFalse
    }

    It 'still refuses a drive root, a one-segment path and the user profile with -MinSegments 2' {
        Test-SafeToDelete -Path 'C:\' -MinSegments 2 | Should -BeFalse
        Test-SafeToDelete -Path 'C:/' -MinSegments 2 | Should -BeFalse
        Test-SafeToDelete -Path '\\server\share' -MinSegments 2 | Should -BeFalse
        Invoke-WithUserProfile -Value 'D:\home\tester' -Block {
            Test-SafeToDelete -Path 'D:\home\tester' -MinSegments 2 | Should -BeFalse
            Test-SafeToDelete -Path 'D:\home' -MinSegments 2 | Should -BeFalse
            Test-SafeToDelete -Path 'D:\home\tester\Huddle' -MinSegments 2 | Should -BeTrue
        }
    }

    It 'accepts a folder with three or more segments that is not special' {
        Test-SafeToDelete -Path 'C:\one\two' | Should -BeTrue
        Test-SafeToDelete -Path 'C:\Users\someone\AppData\Local\Programs\Agency.Huddle' | Should -BeTrue
        Test-SafeToDelete -Path 'C:\one\two\' | Should -BeTrue
    }

    It 'refuses the user profile, however it is spelled, and any folder that contains it' {
        Invoke-WithUserProfile 'D:\home\x\tester' {
            Test-SafeToDelete -Path 'D:\home\x\tester' | Should -BeFalse
            Test-SafeToDelete -Path 'D:\home\x\tester\' | Should -BeFalse
            Test-SafeToDelete -Path 'd:\HOME\X\Tester' | Should -BeFalse
            Test-SafeToDelete -Path 'D:\home\x\tester\other\..' | Should -BeFalse
            Test-SafeToDelete -Path 'D:\home\x' | Should -BeFalse
            Test-SafeToDelete -Path 'D:\home\x\tester\Documents' | Should -BeTrue
            Test-SafeToDelete -Path 'D:\home\x\tester2' | Should -BeTrue
        }
    }

    It 'requires install-state.json only when -RequireStateFile is given' {
        $dir = Join-Path $TestDrive ('safe-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
        Test-SafeToDelete -Path $dir | Should -BeTrue
        Test-SafeToDelete -Path $dir -RequireStateFile | Should -BeFalse
        [System.IO.File]::WriteAllText((Join-Path $dir 'install-state.json'), '{}')
        Test-SafeToDelete -Path $dir -RequireStateFile | Should -BeTrue
    }

    It 'does not accept a folder named install-state.json as the marker' {
        $dir = Join-Path $TestDrive ('marker-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path (Join-Path $dir 'install-state.json') -Force | Out-Null
        Test-SafeToDelete -Path $dir -RequireStateFile | Should -BeFalse
    }

    It 'returns exactly one boolean' {
        $result = @(Test-SafeToDelete -Path 'C:\')
        $result.Count | Should -Be 1
        $result[0] | Should -BeOfType [bool]
    }
}

Describe 'Invoke-Uninstall' {
    BeforeAll {
        function Invoke-WithUserProfile {
            param([string]$Value, [scriptblock]$Block)
            $saved = $env:USERPROFILE
            try {
                $env:USERPROFILE = $Value
                & $Block
            }
            finally {
                $env:USERPROFILE = $saved
            }
        }
    }

    BeforeEach {
        $script:URoot = Join-Path $TestDrive ('uninstall-' + [guid]::NewGuid().ToString('N'))
        $script:UPaths = Resolve-InstallPaths -InstallRoot (Join-Path $script:URoot 'Programs\Agency Huddle') -DataRoot (Join-Path $script:URoot 'Local\Agency Huddle') -ShortcutPath (Join-Path $script:URoot 'menu\Agency Huddle.lnk') -DesktopShortcutPath (Join-Path $script:URoot 'desk\Agency Huddle.lnk')
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:UPaths.ExePath) -Force | Out-Null
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:UPaths.NodeExe) -Force | Out-Null
        New-Item -ItemType Directory -Path (Join-Path $script:UPaths.DataRoot 'data') -Force | Out-Null
        New-Item -ItemType Directory -Path $script:UPaths.CacheDir -Force | Out-Null
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:UPaths.ShortcutPath) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:UPaths.ExePath, 'exe')
        [System.IO.File]::WriteAllText($script:UPaths.NodeExe, 'node')
        [System.IO.File]::WriteAllText($script:UPaths.LauncherPath, 'cmd')
        [System.IO.File]::WriteAllText($script:UPaths.StatePath, '{"schema":"1"}')
        $script:UNotes = Join-Path $script:UPaths.DataRoot 'data\notes.txt'
        [System.IO.File]::WriteAllText($script:UNotes, 'keep me')
        [System.IO.File]::WriteAllText($script:UPaths.ShortcutPath, 'lnk')
        $script:UShortcutTarget = $script:UPaths.LauncherPath
        $script:UPathValue = 'C:\Windows;' + $script:UPaths.InstallRoot + ';C:\Other'
        $script:UStopSawInstall = $null
        Mock Stop-HuddleIfRunning {
            $script:UStopSawInstall = Test-Path -LiteralPath $Paths.InstallRoot
            return $false
        }
        Mock Get-ShortcutTarget { return $script:UShortcutTarget }
        Mock Get-UserPathValue { return $script:UPathValue }
        Mock Set-UserPathValue { $script:UPathValue = $Value }
    }

    It 'removes InstallRoot, the shortcut and the PATH entry, keeps DataRoot and its files, and returns 0' {
        $lines = Get-HostLines { $script:URes = Invoke-Uninstall -Paths $script:UPaths }
        @($script:URes).Count | Should -Be 1
        $script:URes | Should -Be 0
        Test-Path -LiteralPath $script:UPaths.InstallRoot | Should -BeFalse
        Test-Path -LiteralPath $script:UPaths.ShortcutPath | Should -BeFalse
        $script:UPathValue | Should -Be 'C:\Windows;C:\Other'
        Test-Path -LiteralPath $script:UNotes | Should -BeTrue
        Test-Path -LiteralPath $script:UPaths.CacheDir | Should -BeTrue
        ($lines -join "`n") | Should -Not -BeLike '*[[]!!]*'
    }

    # The Desktop shortcut goes with the install when it points at this launcher.
    It 'removes a Desktop shortcut that points at this launcher' {
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:UPaths.DesktopShortcutPath) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:UPaths.DesktopShortcutPath, 'lnk')
        $lines = Get-HostLines { $null = Invoke-Uninstall -Paths $script:UPaths }
        Test-Path -LiteralPath $script:UPaths.DesktopShortcutPath | Should -BeFalse
        ($lines -join "`n") | Should -BeLike '*[[]ok] desktop shortcut - removed the Desktop shortcut*'
    }

    # A Desktop shortcut that points elsewhere is somebody else's and stays, and the output says so.
    It 'keeps a Desktop shortcut that points at another install' {
        New-Item -ItemType Directory -Path (Split-Path -Parent $script:UPaths.DesktopShortcutPath) -Force | Out-Null
        [System.IO.File]::WriteAllText($script:UPaths.DesktopShortcutPath, 'lnk')
        Mock Get-ShortcutTarget { if ($Path -eq $script:UPaths.DesktopShortcutPath) { return 'C:\other\huddle.cmd' } return $script:UShortcutTarget }
        $lines = Get-HostLines { $script:URes = Invoke-Uninstall -Paths $script:UPaths }
        $script:URes | Should -Be 0
        Test-Path -LiteralPath $script:UPaths.DesktopShortcutPath | Should -BeTrue
        Test-Path -LiteralPath $script:UPaths.ShortcutPath | Should -BeFalse
        ($lines -join "`n") | Should -BeLike '*[[]skip] desktop shortcut - kept*'
    }

    It 'with -PurgeData also removes DataRoot' {
        Invoke-Uninstall -Paths $script:UPaths -PurgeData 6>$null | Should -Be 0
        Test-Path -LiteralPath $script:UPaths.InstallRoot | Should -BeFalse
        Test-Path -LiteralPath $script:UPaths.DataRoot | Should -BeFalse
    }

    It 'a second uninstall prints [skip], returns 0 and changes nothing more' {
        $null = Invoke-Uninstall -Paths $script:UPaths 6>$null
        $lines = Get-HostLines { $script:URes = Invoke-Uninstall -Paths $script:UPaths }
        $script:URes | Should -Be 0
        ($lines -join "`n") | Should -BeLike '*[[]skip]*'
        ($lines -join "`n") | Should -Not -BeLike '*[[]!!]*'
        Should -Invoke Stop-HuddleIfRunning -Times 1 -Exactly
        Should -Invoke Set-UserPathValue -Times 1 -Exactly
        Test-Path -LiteralPath $script:UNotes | Should -BeTrue
    }

    It 'calls Stop-HuddleIfRunning first, while the install still exists, and forwards -Force' {
        $null = Invoke-Uninstall -Paths $script:UPaths -Force 6>$null
        Should -Invoke Stop-HuddleIfRunning -Times 1 -Exactly -ParameterFilter { $Force -and $Paths.InstallRoot -eq $script:UPaths.InstallRoot }
        $script:UStopSawInstall | Should -BeTrue
    }

    It 'refuses and deletes nothing when InstallRoot has no install-state.json' {
        Remove-Item -LiteralPath $script:UPaths.StatePath -Force
        $lines = Get-HostLines { $script:URes = Invoke-Uninstall -Paths $script:UPaths -PurgeData }
        $script:URes | Should -Be 1
        $text = $lines -join "`n"
        $text | Should -BeLike '*[[]!!]*'
        $text | Should -BeLike '*fix:*'
        Test-Path -LiteralPath $script:UPaths.ExePath | Should -BeTrue
        Test-Path -LiteralPath $script:UPaths.LauncherPath | Should -BeTrue
        Test-Path -LiteralPath $script:UNotes | Should -BeTrue
        Test-Path -LiteralPath $script:UPaths.ShortcutPath | Should -BeTrue
        $script:UPathValue | Should -BeLike '*Agency Huddle*'
        Should -Invoke Stop-HuddleIfRunning -Times 0 -Exactly
        Should -Invoke Set-UserPathValue -Times 0 -Exactly
    }

    It 'refuses when InstallRoot is a drive root, before it stops, deletes or edits anything' {
        Mock Remove-Item { }
        $rootPaths = Resolve-InstallPaths -InstallRoot 'C:\' -DataRoot $script:UPaths.DataRoot -ShortcutPath $script:UPaths.ShortcutPath -DesktopShortcutPath $script:UPaths.DesktopShortcutPath
        $lines = Get-HostLines { $script:URes = Invoke-Uninstall -Paths $rootPaths -PurgeData }
        $script:URes | Should -Be 1
        ($lines -join "`n") | Should -BeLike '*[[]!!]*'
        Should -Invoke Remove-Item -Times 0 -Exactly
        Should -Invoke Stop-HuddleIfRunning -Times 0 -Exactly
        Should -Invoke Set-UserPathValue -Times 0 -Exactly
        Test-Path -LiteralPath $script:UNotes | Should -BeTrue
    }

    It 'refuses when InstallRoot is the user profile even if it carries a state file' {
        Mock Remove-Item { }
        Invoke-WithUserProfile $script:UPaths.InstallRoot {
            Invoke-Uninstall -Paths $script:UPaths 6>$null | Should -Be 1
        }
        Should -Invoke Remove-Item -Times 0 -Exactly
        Should -Invoke Stop-HuddleIfRunning -Times 0 -Exactly
        Test-Path -LiteralPath $script:UPaths.StatePath | Should -BeTrue
    }

    It 'with -PurgeData refuses an unsafe DataRoot before removing the install' {
        Mock Remove-Item { }
        Invoke-WithUserProfile $script:UPaths.DataRoot {
            Invoke-Uninstall -Paths $script:UPaths -PurgeData 6>$null | Should -Be 1
        }
        Should -Invoke Remove-Item -Times 0 -Exactly
        Should -Invoke Stop-HuddleIfRunning -Times 0 -Exactly
        Test-Path -LiteralPath $script:UPaths.StatePath | Should -BeTrue
        Test-Path -LiteralPath $script:UNotes | Should -BeTrue
    }

    It 'refuses to remove an InstallRoot that holds DataRoot unless -PurgeData is given' {
        $inner = Resolve-InstallPaths -InstallRoot $script:UPaths.InstallRoot -DataRoot (Join-Path $script:UPaths.InstallRoot 'userdata') -ShortcutPath $script:UPaths.ShortcutPath -DesktopShortcutPath $script:UPaths.DesktopShortcutPath
        New-Item -ItemType Directory -Path (Join-Path $inner.DataRoot 'data') -Force | Out-Null
        $innerNotes = Join-Path $inner.DataRoot 'data\notes.txt'
        [System.IO.File]::WriteAllText($innerNotes, 'keep me')
        $lines = Get-HostLines { $script:URes = Invoke-Uninstall -Paths $inner }
        $script:URes | Should -Be 1
        ($lines -join "`n") | Should -BeLike '*fix:*'
        Test-Path -LiteralPath $innerNotes | Should -BeTrue
        Test-Path -LiteralPath $inner.StatePath | Should -BeTrue
    }

    It 'returns 1 with [!!] and fix: when Stop-HuddleIfRunning throws, and deletes nothing' {
        Mock Stop-HuddleIfRunning { throw 'Agency Huddle (pid 42) is still running.' }
        $lines = Get-HostLines { $script:URes = Invoke-Uninstall -Paths $script:UPaths }
        $script:URes | Should -Be 1
        $text = $lines -join "`n"
        $text | Should -BeLike '*[[]!!]*'
        $text | Should -BeLike '*fix:*'
        $text | Should -BeLike '*still running*'
        Test-Path -LiteralPath $script:UPaths.StatePath | Should -BeTrue
        Test-Path -LiteralPath $script:UPaths.ShortcutPath | Should -BeTrue
        Should -Invoke Set-UserPathValue -Times 0 -Exactly
    }

    It 'keeps a shortcut whose target is not this install launcher' {
        $script:UShortcutTarget = 'C:\somewhere\else\huddle.cmd'
        $lines = Get-HostLines { $script:URes = Invoke-Uninstall -Paths $script:UPaths }
        $script:URes | Should -Be 0
        Test-Path -LiteralPath $script:UPaths.ShortcutPath | Should -BeTrue
        Test-Path -LiteralPath $script:UPaths.InstallRoot | Should -BeFalse
        ($lines -join "`n") | Should -BeLike '*[[]skip] shortcut*'
    }

    It 'leaves the PATH alone when InstallRoot is not on it' {
        $script:UPathValue = 'C:\Windows;C:\Other'
        Invoke-Uninstall -Paths $script:UPaths 6>$null | Should -Be 0
        Should -Invoke Set-UserPathValue -Times 0 -Exactly
        $script:UPathValue | Should -Be 'C:\Windows;C:\Other'
    }

    It 'removes the PATH entry however it is spelled (case, trailing backslash)' {
        $script:UPathValue = 'C:\Windows;' + $script:UPaths.InstallRoot.ToUpperInvariant() + '\;C:\Other'
        Invoke-Uninstall -Paths $script:UPaths 6>$null | Should -Be 0
        $script:UPathValue | Should -Be 'C:\Windows;C:\Other'
    }

    It 'with -PurgeData and nothing installed still removes an existing DataRoot' {
        Remove-Item -LiteralPath $script:UPaths.InstallRoot -Recurse -Force
        Remove-Item -LiteralPath $script:UPaths.ShortcutPath -Force
        $script:UPathValue = 'C:\Windows'
        Invoke-Uninstall -Paths $script:UPaths -PurgeData 6>$null | Should -Be 0
        Test-Path -LiteralPath $script:UPaths.DataRoot | Should -BeFalse
        Should -Invoke Stop-HuddleIfRunning -Times 0 -Exactly
    }

    It 'keeps install-state.json and returns 1 when a file cannot be removed, so the uninstall can be retried' -Skip:(-not $IsWindows) {
        $stream = [System.IO.File]::Open($script:UPaths.ExePath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::None)
        try {
            $lines = Get-HostLines { $script:URes = Invoke-Uninstall -Paths $script:UPaths }
        }
        finally {
            $stream.Dispose()
        }

        $script:URes | Should -Be 1
        ($lines -join "`n") | Should -BeLike '*[[]!!]*'
        Test-Path -LiteralPath $script:UPaths.StatePath | Should -BeTrue
        Test-Path -LiteralPath $script:UNotes | Should -BeTrue
    }
}

Describe 'Orchestration seams' {
    It 'Enter-InstallerMutex returns a releaser, a second process sees it held, and releasing frees it' {
        $quotedScript = $ScriptPath.Replace("'", "''")
        $childCommand = "`$env:HUDDLE_INSTALL_NO_MAIN='1'; . '$quotedScript'; `$r = Enter-InstallerMutex; if (`$r) { & `$r; 'FREE' } else { 'HELD' }"
        $exe = (Get-Process -Id $PID).Path
        $releaser = Enter-InstallerMutex
        try {
            $releaser | Should -BeOfType [scriptblock]
            $whileHeld = (& $exe -NoProfile -Command $childCommand) -join ''
        }
        finally {
            if ($releaser) {
                & $releaser
            }
        }

        $whileHeld | Should -Be 'HELD'
        $afterRelease = (& $exe -NoProfile -Command $childCommand) -join ''
        $afterRelease | Should -Be 'FREE'
    }

    It 'Test-InteractiveSession is false when <Name> is set' -ForEach @(
        @{ Name = 'NO_BROWSER' },
        @{ Name = 'SSH_CONNECTION' },
        @{ Name = 'SSH_CLIENT' },
        @{ Name = 'SSH_TTY' },
        @{ Name = 'CLAUDE_CODE_REMOTE' }
    ) {
        $saved = [Environment]::GetEnvironmentVariable($Name)
        try {
            [Environment]::SetEnvironmentVariable($Name, '1')
            Test-InteractiveSession | Should -BeFalse
        }
        finally {
            [Environment]::SetEnvironmentVariable($Name, $saved)
        }
    }

    It 'Invoke-ClaudeAuthStatus returns a non-zero code when the binary is missing' {
        $code = Invoke-ClaudeAuthStatus -ClaudePath (Join-Path $TestDrive 'no-such-claude.exe')
        $code | Should -Not -Be 0
    }

    It 'Invoke-ClaudeAuthStatus returns the exit code of the binary and prints nothing' {
        $ok = Join-Path $TestDrive 'claude-ok.cmd'
        $bad = Join-Path $TestDrive 'claude-bad.cmd'
        [System.IO.File]::WriteAllText($ok, "@echo off`r`necho {secret}`r`nexit /b 0`r`n")
        [System.IO.File]::WriteAllText($bad, "@echo off`r`necho {secret}`r`nexit /b 1`r`n")
        $lines = Get-HostLines {
            $script:AuthOk = Invoke-ClaudeAuthStatus -ClaudePath $ok
            $script:AuthBad = Invoke-ClaudeAuthStatus -ClaudePath $bad
        }
        $script:AuthOk | Should -Be 0
        $script:AuthBad | Should -Be 1
        ($lines -join "`n") | Should -Not -BeLike '*secret*'
    }

    It 'Invoke-ClaudeAuthStatus gives up after the time cap and reports not signed in' {
        $slow = Join-Path $TestDrive 'claude-slow.cmd'
        [System.IO.File]::WriteAllText($slow, "@echo off`r`nping -n 8 127.0.0.1 > nul`r`nexit /b 0`r`n")
        $watch = [System.Diagnostics.Stopwatch]::StartNew()
        $code = Invoke-ClaudeAuthStatus -ClaudePath $slow -TimeoutSeconds 1
        $watch.Stop()
        $code | Should -Not -Be 0
        $watch.Elapsed.TotalSeconds | Should -BeLessThan 6
    }

    It 'Start-HuddleLauncher throws a clear message for a missing launcher' {
        { Start-HuddleLauncher -LauncherPath (Join-Path $TestDrive 'no-such-huddle.cmd') } | Should -Throw '*no-such-huddle.cmd*'
    }

    It 'Test-PathWritable leaves the modification time of an existing folder as it found it' {
        $folder = Join-Path $TestDrive 'writable-mtime'
        New-Item -ItemType Directory -Path $folder | Out-Null
        $old = [datetime]::SpecifyKind([datetime]'2020-01-01 00:00:00', [System.DateTimeKind]::Utc)
        [System.IO.Directory]::SetLastWriteTimeUtc($folder, $old)
        Test-PathWritable -Path $folder | Should -BeTrue
        [System.IO.Directory]::GetLastWriteTimeUtc($folder).Ticks | Should -Be $old.Ticks
    }
}

Describe 'Invoke-Main orchestration' {
    BeforeAll {
        # A folder that plays the GitHub release: huddle-win-x64.zip plus SHA256SUMS. Returns the zip's hash.
        function New-ReleaseFolder {
            param([string]$Dir, [string]$ExeText = 'exe v1', [string]$Version = '1.2.3')
            New-Item -ItemType Directory -Path $Dir -Force | Out-Null
            $src = Join-Path $TestDrive ('rel-src-' + [guid]::NewGuid().ToString('N'))
            New-Item -ItemType Directory -Path (Join-Path $src 'app') -Force | Out-Null
            New-Item -ItemType Directory -Path (Join-Path $src 'tools\acp') -Force | Out-Null
            [System.IO.File]::WriteAllText((Join-Path $src 'app\Huddle.App.exe'), $ExeText)
            [System.IO.File]::WriteAllText((Join-Path $src 'tools\acp\package.json'), '{}')
            [System.IO.File]::WriteAllText((Join-Path $src 'tools\acp\package-lock.json'), '{"lockfileVersion":3}')
            [System.IO.File]::WriteAllText((Join-Path $src 'release-info.json'), ('{"schema":"1","version":"' + $Version + '","rid":"win-x64","nodeVersion":"v24.21.0"}'))
            $zip = Join-Path $Dir 'huddle-win-x64.zip'
            Compress-Archive -Path (Join-Path $src '*') -DestinationPath $zip -Force
            $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
            [System.IO.File]::WriteAllText((Join-Path $Dir 'SHA256SUMS'), ($hash + '  huddle-win-x64.zip' + "`n" + ('e' * 64) + '  install.ps1' + "`n"))
            return $hash
        }

        # A folder that plays nodejs.org/dist/v24.21.0: the win-x64 and win-arm64 zips plus SHASUMS256.txt.
        function New-FakeNodeDist {
            param([string]$Dir)
            New-Item -ItemType Directory -Path $Dir -Force | Out-Null
            $sums = ''
            foreach ($rid in @('win-x64', 'win-arm64')) {
                $wrapper = 'node-v24.21.0-' + $rid
                $src = Join-Path $TestDrive ('node-src-' + [guid]::NewGuid().ToString('N'))
                New-Item -ItemType Directory -Path (Join-Path $src "$wrapper\node_modules\npm\bin") -Force | Out-Null
                [System.IO.File]::WriteAllText((Join-Path $src "$wrapper\node.exe"), ('node v24.21.0 ' + $rid))
                [System.IO.File]::WriteAllText((Join-Path $src "$wrapper\node_modules\npm\bin\npm-cli.js"), '// npm cli')
                $zip = Join-Path $Dir ($wrapper + '.zip')
                Compress-Archive -Path (Join-Path $src $wrapper) -DestinationPath $zip -Force
                $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
                $sums += ($hash + '  ' + $wrapper + ".zip`n")
            }

            [System.IO.File]::WriteAllText((Join-Path $Dir 'SHASUMS256.txt'), $sums)
        }

        # Adds huddle-win-arm64.zip (a copy of the x64 zip) to a release folder and to its SHA256SUMS.
        function Add-Arm64Build {
            param([string]$Dir)
            $zip = Join-Path $Dir 'huddle-win-arm64.zip'
            Copy-Item -LiteralPath (Join-Path $Dir 'huddle-win-x64.zip') -Destination $zip -Force
            $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
            [System.IO.File]::AppendAllText((Join-Path $Dir 'SHA256SUMS'), ($hash + '  huddle-win-arm64.zip' + "`n"))
        }

        # Runs Invoke-Main and returns its exit code and everything it wrote to the host.
        function Invoke-MainCapture {
            param([hashtable]$Arguments)
            $all = @(Invoke-Main @Arguments 6>&1)
            $code = $null
            $lines = @()
            foreach ($item in $all) {
                if ($item -is [int]) {
                    $code = $item
                }
                else {
                    $lines += [string]$item
                }
            }

            return [pscustomobject]@{ Code = $code; Lines = $lines; Text = ($lines -join "`n") }
        }

        # Path + length + mtime of the folder and everything below it.
        function Get-TreeSnapshot {
            param([string]$Root)
            $items = @(Get-Item -LiteralPath $Root -Force) + @(Get-ChildItem -LiteralPath $Root -Recurse -Force)
            $rows = foreach ($item in $items) {
                $length = '-'
                if (-not $item.PSIsContainer) {
                    $length = [string]$item.Length
                }

                $item.FullName + '|' + $length + '|' + $item.LastWriteTimeUtc.Ticks
            }

            return (@($rows | Sort-Object) -join "`n")
        }

        # Moves every modification time far into the past so that any later rewrite is visible.
        function Set-TreeOld {
            param([string]$Root)
            $old = [datetime]::SpecifyKind([datetime]'2020-01-01 00:00:00', [System.DateTimeKind]::Utc)
            foreach ($item in @(Get-ChildItem -LiteralPath $Root -Recurse -Force | Where-Object { -not $_.PSIsContainer })) {
                [System.IO.File]::SetLastWriteTimeUtc($item.FullName, $old)
            }

            foreach ($item in @(Get-ChildItem -LiteralPath $Root -Recurse -Force | Where-Object { $_.PSIsContainer })) {
                [System.IO.Directory]::SetLastWriteTimeUtc($item.FullName, $old)
            }

            [System.IO.Directory]::SetLastWriteTimeUtc($Root, $old)
        }
    }

    BeforeEach {
        $script:ORoot = Join-Path $TestDrive ('orch-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $script:ORoot | Out-Null
        $script:OInstall = Join-Path $script:ORoot 'install'
        $script:OData = Join-Path $script:ORoot 'data-root'
        $script:ORelease = Join-Path $script:ORoot 'release'
        $script:ONode = Join-Path $script:ORoot 'node-dist'
        $script:OPaths = Resolve-InstallPaths -InstallRoot $script:OInstall -DataRoot $script:OData
        $script:OHash = New-ReleaseFolder -Dir $script:ORelease
        New-FakeNodeDist -Dir $script:ONode
        $script:OArgs = @{ BaseUrl = $script:ORelease; InstallRoot = $script:OInstall; DataRoot = $script:OData; NoLaunch = $true }
        $script:OReleased = 0
        $script:OReleaser = { $script:OReleased++ }
        $script:ONpmExit = 0
        $script:OFakeLnk = $null
        $script:OFakePath = 'C:\Windows'

        Mock Get-OsBuild { 22631 }
        Mock Get-HostArchitecture { 'AMD64' }
        Mock Test-CommandAvailable { $true }
        Mock Get-FreeDiskMb { 100000 }
        Mock Test-UrlReachable { $true }
        Mock Enter-InstallerMutex { return $script:OReleaser }
        Mock Invoke-Tar { Expand-Archive -LiteralPath $Archive -DestinationPath $Destination -Force }
        Mock Stop-HuddleIfRunning { return $false }
        Mock Get-InstalledNodeVersion { return 'v24.21.0' }
        Mock Invoke-Download { Copy-Item -LiteralPath (Join-Path $script:ONode $Url.Substring($Url.LastIndexOf('/') + 1)) -Destination $OutFile -Force }
        Mock Invoke-NpmCi {
            if ($script:ONpmExit -eq 0) {
                $entry = Join-Path $WorkingDirectory 'node_modules\@agentclientprotocol\claude-agent-acp\dist\index.js'
                New-Item -ItemType Directory -Path (Split-Path -Parent $entry) -Force | Out-Null
                [System.IO.File]::WriteAllText($entry, '// adapter')
            }

            return $script:ONpmExit
        }
        Mock Get-ShortcutTarget { return $script:OFakeLnk }
        Mock New-HuddleShortcut { $script:OFakeLnk = $Target }
        Mock Get-UserPathValue { return $script:OFakePath }
        Mock Set-UserPathValue { $script:OFakePath = $Value }
        Mock Test-InteractiveSession { return $false }
        Mock Get-DesktopFolder { return (Join-Path $script:ORoot 'desktop') }
        Mock Read-HuddleYesNo { return $false }
        Mock Invoke-ClaudeAuthStatus { return 0 }
        Mock Start-HuddleLauncher { }
    }

    It 'first run exits 0, runs every step and writes every state key' {
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        foreach ($step in @('app', 'node', 'adapter', 'launcher')) {
            $result.Text | Should -BeLike ('*[[]ok] ' + $step + '*')
        }

        $result.Text | Should -BeLike '*Agency Huddle 1.2.3 installed.*'
        $state = Read-InstallState -Path $script:OPaths.StatePath
        $state.version | Should -Be '1.2.3'
        $state.appSha256 | Should -Be $script:OHash
        $state.nodeVersion | Should -Be 'v24.21.0'
        $state.lockSha256 | Should -Be (Get-FileSha256 -Path (Join-Path $script:OInstall 'tools\acp\package-lock.json'))
        $state.rid | Should -Be 'win-x64'
        Test-Path -LiteralPath $script:OPaths.ExePath | Should -BeTrue
        Test-Path -LiteralPath $script:OPaths.NodeExe | Should -BeTrue
        Test-Path -LiteralPath $script:OPaths.AdapterEntry | Should -BeTrue
        Test-Path -LiteralPath $script:OPaths.LauncherPath | Should -BeTrue
        Test-Path -LiteralPath ($script:OInstall + '.staging') | Should -BeFalse
        Test-Path -LiteralPath ($script:OInstall + '.old') | Should -BeFalse
    }

    # Desktop shortcut through the whole install: asked once, remembered, repaired, and named in the closing message.
    It 'an interactive yes creates the Desktop shortcut, is stored, is not asked again, and the closing message names it' {
        $desk = Join-Path $script:ORoot 'desktop\Agency Huddle.lnk'
        $script:OLnks = @{}
        Mock Get-ShortcutTarget { return $script:OLnks[$Path] }
        Mock New-HuddleShortcut { $script:OLnks[$Path] = $Target }
        Mock Test-InteractiveSession { return $true }
        Mock Read-HuddleYesNo { return $true }
        $first = Invoke-MainCapture -Arguments $script:OArgs
        $first.Code | Should -Be 0
        $script:OLnks[$desk] | Should -Be $script:OPaths.LauncherPath
        (Read-InstallState -Path $script:OPaths.StatePath).desktopShortcut | Should -Be 'yes'
        $first.Text | Should -BeLike '*choose Agency Huddle (or use the icon on your Desktop).*'
        $first.Text | Should -BeLike '*huddle stop*'
        $second = Invoke-MainCapture -Arguments $script:OArgs
        $second.Code | Should -Be 0
        Should -Invoke Read-HuddleYesNo -Times 1 -Exactly
        $second.Text | Should -BeLike '*(or use the icon on your Desktop)*'
    }

    # A stored yes repairs a Desktop shortcut the person deleted, with nobody at the console.
    It 'a stored yes recreates a deleted Desktop shortcut on an upgrade run' {
        $desk = Join-Path $script:ORoot 'desktop\Agency Huddle.lnk'
        $script:OLnks = @{}
        Mock Get-ShortcutTarget { return $script:OLnks[$Path] }
        Mock New-HuddleShortcut { $script:OLnks[$Path] = $Target }
        $null = Invoke-MainCapture -Arguments ($script:OArgs + @{ DesktopShortcut = $true })
        $script:OLnks.Remove($desk)
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        $script:OLnks[$desk] | Should -Be $script:OPaths.LauncherPath
        Should -Invoke Read-HuddleYesNo -Times 0 -Exactly
    }

    # A no is remembered too, and a later switch overrides it and updates the stored answer.
    It 'a stored no is not asked again, and -DesktopShortcut overrides it and stores yes' {
        $script:OLnks = @{}
        Mock Get-ShortcutTarget { return $script:OLnks[$Path] }
        Mock New-HuddleShortcut { $script:OLnks[$Path] = $Target }
        Mock Test-InteractiveSession { return $true }
        Mock Read-HuddleYesNo { return $false }
        $null = Invoke-MainCapture -Arguments $script:OArgs
        (Read-InstallState -Path $script:OPaths.StatePath).desktopShortcut | Should -Be 'no'
        $again = Invoke-MainCapture -Arguments $script:OArgs
        Should -Invoke Read-HuddleYesNo -Times 1 -Exactly
        $again.Text | Should -Not -BeLike '*icon on your Desktop*'
        $null = Invoke-MainCapture -Arguments ($script:OArgs + @{ DesktopShortcut = $true })
        (Read-InstallState -Path $script:OPaths.StatePath).desktopShortcut | Should -Be 'yes'
        @($script:OLnks.Keys | Where-Object { $_ -like '*desktop*' }).Count | Should -Be 1
    }

    # No console and no switch: no shortcut, no question, the plain closing message, and an old state file stays valid.
    It 'a non-interactive run with no choice makes no Desktop shortcut, asks nothing and stores nothing' {
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        Should -Invoke Read-HuddleYesNo -Times 0 -Exactly
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly
        $result.Text | Should -BeLike '*choose Agency Huddle.*'
        $result.Text | Should -Not -BeLike '*icon on your Desktop*'
        $state = Read-InstallState -Path $script:OPaths.StatePath
        $state.PSObject.Properties['desktopShortcut'] | Should -BeNullOrEmpty
    }

    # An unwritable state file only costs the remembered answer: the install still succeeds and says so.
    It 'a state write that throws for the Desktop answer is a skip line and the install still exits 0' {
        $script:RealUpdateState = ${function:Update-InstallState}
        Mock Update-InstallState { & $script:RealUpdateState -Path $Path -Values $Values -Changes $Changes }
        Mock Update-InstallState { throw 'disk full' } -ParameterFilter { $Changes.Contains('desktopShortcut') }
        $result = Invoke-MainCapture -Arguments ($script:OArgs + @{ DesktopShortcut = $true })
        $result.Text | Should -Not -BeLike '*[[]!!]*'
        $result.Code | Should -Be 0
        $result.Text | Should -BeLike '*[[]skip] desktop shortcut - could not remember the answer: disk full*'
    }

    # HUDDLE_DESKTOP_SHORTCUT=1 is a yes without a switch.
    It 'HUDDLE_DESKTOP_SHORTCUT=1 creates the Desktop shortcut without a console' {
        $script:OLnks = @{}
        Mock Get-ShortcutTarget { return $script:OLnks[$Path] }
        Mock New-HuddleShortcut { $script:OLnks[$Path] = $Target }
        $saved = $env:HUDDLE_DESKTOP_SHORTCUT
        try {
            $env:HUDDLE_DESKTOP_SHORTCUT = '1'
            $null = Invoke-MainCapture -Arguments $script:OArgs
        }
        finally {
            $env:HUDDLE_DESKTOP_SHORTCUT = $saved
        }

        Should -Invoke New-HuddleShortcut -Times 2 -Exactly
        Should -Invoke New-HuddleShortcut -Times 1 -Exactly -ParameterFilter { $Path -like '*desktop*Agency Huddle.lnk' }
    }

    # -NoShellIntegration skips the question and the shortcut together.
    It '-NoShellIntegration asks nothing and makes no Desktop shortcut even with -DesktopShortcut' {
        Mock Test-InteractiveSession { return $true }
        $result = Invoke-MainCapture -Arguments ($script:OArgs + @{ NoShellIntegration = $true; DesktopShortcut = $true })
        $result.Code | Should -Be 0
        Should -Invoke Read-HuddleYesNo -Times 0 -Exactly
        Should -Invoke New-HuddleShortcut -Times 0 -Exactly
        $result.Text | Should -Not -BeLike '*desktop shortcut*'
    }

    It 'an ARM64 PC installs the win-arm64 release, ARM64 Node and checks the arm64 Claude binary' {
        Mock Get-HostArchitecture { 'ARM64' }
        Mock Test-InteractiveSession { return $true }
        Add-Arm64Build -Dir $script:ORelease
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        $result.Text | Should -Not -BeLike '*no ARM64 build*'
        (Read-InstallState -Path $script:OPaths.StatePath).rid | Should -Be 'win-arm64'
        Should -Invoke Invoke-Download -Times 1 -Exactly -ParameterFilter { $Url -like '*/node-v24.21.0-win-arm64.zip' }
        Should -Invoke Invoke-Download -Times 0 -Exactly -ParameterFilter { $Url -like '*/node-v24.21.0-win-x64.zip' }
        $claude = Join-Path $script:OInstall 'tools\acp\node_modules\@anthropic-ai\claude-agent-sdk-win32-arm64\claude.exe'
        Should -Invoke Invoke-ClaudeAuthStatus -Times 1 -Exactly -ParameterFilter { $ClaudePath -eq $claude }
    }

    It 'an ARM64 PC given a release without an ARM64 build installs the x64 one' {
        Mock Get-HostArchitecture { 'ARM64' }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        $result.Text | Should -BeLike '*this release has no ARM64 build; installing the x64 build*'
        (Read-InstallState -Path $script:OPaths.StatePath).rid | Should -Be 'win-x64'
        Should -Invoke Invoke-Download -Times 1 -Exactly -ParameterFilter { $Url -like '*/node-v24.21.0-win-x64.zip' }
    }

    It 'an x64 install on an ARM64 PC moves to the native build: node and adapter install again' {
        $first = Invoke-MainCapture -Arguments $script:OArgs
        $first.Code | Should -Be 0
        Mock Get-HostArchitecture { 'ARM64' }
        Add-Arm64Build -Dir $script:ORelease
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        $result.Text | Should -BeLike '*[[]ok] node*'
        $result.Text | Should -BeLike '*[[]ok] adapter*'
        (Read-InstallState -Path $script:OPaths.StatePath).rid | Should -Be 'win-arm64'
        Should -Invoke Invoke-Download -Times 1 -Exactly -ParameterFilter { $Url -like '*/node-v24.21.0-win-arm64.zip' }
    }

    It 'a state file written before the rid key reads as win-x64: an x64 rerun skips node and adapter' {
        $first = Invoke-MainCapture -Arguments $script:OArgs
        $first.Code | Should -Be 0
        $old = Read-InstallState -Path $script:OPaths.StatePath
        Write-InstallState -Path $script:OPaths.StatePath -State @{ version = $old.version; appSha256 = $old.appSha256; nodeVersion = $old.nodeVersion; lockSha256 = $old.lockSha256 }
        (Read-InstallState -Path $script:OPaths.StatePath).PSObject.Properties['rid'] | Should -BeNullOrEmpty
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        $result.Text | Should -BeLike '*[[]skip] node*'
        $result.Text | Should -BeLike '*[[]skip] adapter*'
        (Read-InstallState -Path $script:OPaths.StatePath).rid | Should -Be 'win-x64'
    }

    It 'takes the install mutex once and releases it once' {
        $null = Invoke-MainCapture -Arguments $script:OArgs
        Should -Invoke Enter-InstallerMutex -Times 1 -Exactly
        $script:OReleased | Should -Be 1
    }

    It 'second run skips every step, says it is up to date and changes no file in InstallRoot' {
        $first = Invoke-MainCapture -Arguments $script:OArgs
        $first.Code | Should -Be 0
        Set-TreeOld -Root $script:OInstall
        $before = Get-TreeSnapshot -Root $script:OInstall

        Mock Invoke-Tar { throw 'the second run must not extract anything' }
        Mock Invoke-Download { throw 'the second run must not download anything' }
        Mock Invoke-NpmCi { throw 'the second run must not run npm' }
        Mock Stop-HuddleIfRunning { throw 'the second run must not stop the app' }
        Mock New-HuddleShortcut { throw 'the second run must not rewrite the shortcut' }
        Mock Set-UserPathValue { throw 'the second run must not edit the PATH' }

        $second = Invoke-MainCapture -Arguments $script:OArgs
        $second.Code | Should -Be 0
        foreach ($step in @('app', 'node', 'adapter', 'launcher', 'shortcut', 'path')) {
            $second.Text | Should -BeLike ('*[[]skip] ' + $step + '*')
        }

        $second.Text | Should -BeLike '*Already up to date (1.2.3).*'
        $second.Text | Should -Not -BeLike '*installed.*'
        (Get-TreeSnapshot -Root $script:OInstall) | Should -BeExactly $before
    }

    It 'an up-to-date run with an empty download cache never fetches the app zip or anything else' {
        $first = Invoke-MainCapture -Arguments $script:OArgs
        $first.Code | Should -Be 0
        if (Test-Path -LiteralPath $script:OPaths.CacheDir) {
            Remove-Item -LiteralPath $script:OPaths.CacheDir -Recurse -Force
        }

        New-Item -ItemType Directory -Path $script:OPaths.CacheDir -Force | Out-Null
        $script:OFetched = @()
        $script:ODownloads = 0
        Mock Get-VerifiedAsset {
            $script:OFetched += $Name
            return (Join-Path $script:ORelease $Name)
        }
        Mock Invoke-Download { $script:ODownloads++ }

        $second = Invoke-MainCapture -Arguments $script:OArgs
        $second.Code | Should -Be 0
        $second.Text | Should -BeLike '*[[]skip] app - already installed*'
        $second.Text | Should -BeLike '*Already up to date (1.2.3).*'
        @($script:OFetched).Count | Should -Be 0
        $script:ODownloads | Should -Be 0
        @(Get-ChildItem -LiteralPath $script:OPaths.CacheDir -Force).Count | Should -Be 0
    }

    It 'a run with a changed archive fetches the app zip once' {
        $first = Invoke-MainCapture -Arguments $script:OArgs
        $first.Code | Should -Be 0
        $null = New-ReleaseFolder -Dir $script:ORelease -ExeText 'exe v2'
        $script:OFetched = @()
        Mock Get-VerifiedAsset {
            $script:OFetched += $Name
            return (Join-Path $script:ORelease $Name)
        }

        $second = Invoke-MainCapture -Arguments $script:OArgs
        $second.Code | Should -Be 0
        Should -Invoke Get-VerifiedAsset -Times 1 -Exactly
        @($script:OFetched) | Should -Be @('huddle-win-x64.zip')
        $second.Text | Should -BeLike '*[[]ok] app*'
    }

    It 'a missing app host fetches the app zip even when the state hash matches' {
        $first = Invoke-MainCapture -Arguments $script:OArgs
        $first.Code | Should -Be 0
        Remove-Item -LiteralPath $script:OPaths.ExePath -Force
        $script:OFetched = @()
        Mock Get-VerifiedAsset {
            $script:OFetched += $Name
            return (Join-Path $script:ORelease $Name)
        }

        $second = Invoke-MainCapture -Arguments $script:OArgs
        $second.Code | Should -Be 0
        Should -Invoke Get-VerifiedAsset -Times 1 -Exactly
        Test-Path -LiteralPath $script:OPaths.ExePath | Should -BeTrue
    }

    It '-Force fetches the app zip even when the step is satisfied' {
        $first = Invoke-MainCapture -Arguments $script:OArgs
        $first.Code | Should -Be 0
        $script:OFetched = @()
        Mock Get-VerifiedAsset {
            $script:OFetched += $Name
            return (Join-Path $script:ORelease $Name)
        }

        $second = Invoke-MainCapture -Arguments ($script:OArgs + @{ Force = $true })
        $second.Code | Should -Be 0
        Should -Invoke Get-VerifiedAsset -Times 1 -Exactly
        @($script:OFetched) | Should -Be @('huddle-win-x64.zip')
    }

    It 'a run with a changed archive runs only the app step and keeps the data folder' {
        $first = Invoke-MainCapture -Arguments $script:OArgs
        $first.Code | Should -Be 0
        $marker = Join-Path $script:OData 'data\marker.txt'
        New-Item -ItemType Directory -Path (Split-Path -Parent $marker) -Force | Out-Null
        [System.IO.File]::WriteAllText($marker, 'keep me')
        $newHash = New-ReleaseFolder -Dir $script:ORelease -ExeText 'exe v2'
        $newHash | Should -Not -Be $script:OHash

        Mock Invoke-NpmCi { throw 'the adapter step must be skipped' }
        Mock Invoke-Download { throw 'the node step must be skipped' }

        $second = Invoke-MainCapture -Arguments $script:OArgs
        $second.Code | Should -Be 0
        $second.Text | Should -BeLike '*[[]ok] app*'
        $second.Text | Should -BeLike '*[[]skip] node*'
        $second.Text | Should -BeLike '*[[]skip] adapter*'
        $second.Text | Should -BeLike '*Agency Huddle 1.2.3 installed.*'
        [System.IO.File]::ReadAllText($script:OPaths.ExePath) | Should -Be 'exe v2'
        [System.IO.File]::ReadAllText($marker) | Should -Be 'keep me'
        (Read-InstallState -Path $script:OPaths.StatePath).appSha256 | Should -Be $newHash
    }

    It 'an interrupted run leaves appSha256 and nodeVersion but no lockSha256, and the next run resumes at the adapter' {
        $script:ONpmExit = 1
        $first = Invoke-MainCapture -Arguments $script:OArgs
        $first.Code | Should -Be 1
        $first.Text | Should -BeLike '*[[]!!] adapter*'
        $first.Text | Should -BeLike '*fix:*'
        $first.Text | Should -Not -BeLike '*ScriptStackTrace*'
        $first.Text | Should -Not -BeLike '*at <ScriptBlock>*'
        $first.Text | Should -Not -BeLike '*installed.*'
        $state = Read-InstallState -Path $script:OPaths.StatePath
        $state.appSha256 | Should -Be $script:OHash
        $state.nodeVersion | Should -Be 'v24.21.0'
        $state.PSObject.Properties['lockSha256'] | Should -BeNullOrEmpty
        $script:OReleased | Should -Be 1

        $script:ONpmExit = 0
        Mock Invoke-Tar { throw 'the resumed run must not extract anything' }
        Mock Invoke-Download { throw 'the resumed run must not download anything' }
        $second = Invoke-MainCapture -Arguments $script:OArgs
        $second.Code | Should -Be 0
        $second.Text | Should -BeLike '*[[]skip] app*'
        $second.Text | Should -BeLike '*[[]skip] node*'
        $second.Text | Should -BeLike '*[[]ok] adapter*'
        (Read-InstallState -Path $script:OPaths.StatePath).lockSha256 | Should -Not -BeNullOrEmpty
    }

    It 'a second installer at the same time exits 1 with a fix line and installs nothing' {
        Mock Enter-InstallerMutex { return $null }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 1
        $result.Text | Should -BeLike '*[[]!!]*'
        $result.Text | Should -BeLike '*fix:*'
        Test-Path -LiteralPath $script:OInstall | Should -BeFalse
        Test-Path -LiteralPath $script:OData | Should -BeFalse
        $script:OReleased | Should -Be 0
    }

    It 'an unmet prerequisite exits 2, creates nothing and still releases the mutex' {
        Mock Get-OsBuild { 17000 }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 2
        $result.Text | Should -BeLike '*[[]!!] OS*'
        Test-Path -LiteralPath $script:OInstall | Should -BeFalse
        Test-Path -LiteralPath $script:OData | Should -BeFalse
        $script:OReleased | Should -Be 1
    }

    It '-CheckOnly exits 0 when everything is met and installs nothing' {
        $result = Invoke-MainCapture -Arguments ($script:OArgs + @{ CheckOnly = $true })
        $result.Code | Should -Be 0
        Test-Path -LiteralPath $script:OInstall | Should -BeFalse
        Test-Path -LiteralPath $script:OData | Should -BeFalse
        Should -Invoke Start-HuddleLauncher -Times 0 -Exactly
    }

    It '-CheckOnly exits 2 when a prerequisite is unmet' {
        Mock Test-CommandAvailable { $false }
        $result = Invoke-MainCapture -Arguments ($script:OArgs + @{ CheckOnly = $true })
        $result.Code | Should -Be 2
    }

    It '-PurgeData without -Uninstall exits 3 with a fix line before taking the mutex' {
        $result = Invoke-MainCapture -Arguments ($script:OArgs + @{ PurgeData = $true })
        $result.Code | Should -Be 3
        $result.Text | Should -BeLike '*[[]!!]*'
        $result.Text | Should -BeLike '*fix:*-Uninstall*'
        Should -Invoke Enter-InstallerMutex -Times 0 -Exactly
        Test-Path -LiteralPath $script:OInstall | Should -BeFalse
    }

    It '-Uninstall does not check prerequisites, takes the mutex, passes -PurgeData and returns the uninstall code' {
        Mock Get-OsBuild { 17000 }
        Mock Test-UrlReachable { $false }
        Mock Invoke-Uninstall { return 0 }
        $result = Invoke-MainCapture -Arguments @{ Uninstall = $true; PurgeData = $true; InstallRoot = $script:OInstall; DataRoot = $script:OData }
        $result.Code | Should -Be 0
        Should -Invoke Invoke-Uninstall -Times 1 -Exactly -ParameterFilter { $PurgeData -eq $true }
        Should -Invoke Enter-InstallerMutex -Times 1 -Exactly
        $script:OReleased | Should -Be 1
    }

    It '-Uninstall maps a failed uninstall to exit 1' {
        Mock Invoke-Uninstall { return 1 }
        $result = Invoke-MainCapture -Arguments @{ Uninstall = $true; InstallRoot = $script:OInstall; DataRoot = $script:OData }
        $result.Code | Should -Be 1
        Should -Invoke Invoke-Uninstall -Times 1 -Exactly -ParameterFilter { -not $PurgeData }
        $script:OReleased | Should -Be 1
    }

    It 'a missing SHA256SUMS exits 1 with [!!] and fix, no stack trace, and installs nothing' {
        Remove-Item -LiteralPath (Join-Path $script:ORelease 'SHA256SUMS')
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 1
        $result.Text | Should -BeLike '*[[]!!]*'
        $result.Text | Should -BeLike '*fix:*'
        $result.Text | Should -Not -BeLike '*ScriptStackTrace*'
        $result.Text | Should -Not -BeLike '*at <ScriptBlock>*'
        Test-Path -LiteralPath $script:OInstall | Should -BeFalse
        $script:OReleased | Should -Be 1
    }

    It 'an archive that does not match SHA256SUMS exits 1 and installs nothing' {
        [System.IO.File]::WriteAllText((Join-Path $script:ORelease 'SHA256SUMS'), (('0' * 64) + "  huddle-win-x64.zip`n"))
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 1
        $result.Text | Should -BeLike '*[[]!!]*'
        Test-Path -LiteralPath $script:OInstall | Should -BeFalse
    }

    It '-NoShellIntegration installs without touching the shortcut or the user PATH' {
        $arguments = $script:OArgs.Clone()
        $arguments['NoShellIntegration'] = $true
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 0
        Test-Path -LiteralPath $script:OPaths.LauncherPath -PathType Leaf | Should -BeTrue
        Should -Invoke New-HuddleShortcut -Times 0 -Exactly
        Should -Invoke Set-UserPathValue -Times 0 -Exactly
        $result.Text | Should -Not -BeLike '*[[]ok] shortcut*'
        $result.Text | Should -Not -BeLike '*[[]ok] path*'
    }

    It 'HUDDLE_NO_SHELL_INTEGRATION=1 does the same as the switch' {
        $saved = [Environment]::GetEnvironmentVariable('HUDDLE_NO_SHELL_INTEGRATION')
        try {
            [Environment]::SetEnvironmentVariable('HUDDLE_NO_SHELL_INTEGRATION', '1')
            $result = Invoke-MainCapture -Arguments $script:OArgs
        }
        finally {
            [Environment]::SetEnvironmentVariable('HUDDLE_NO_SHELL_INTEGRATION', $saved)
        }

        $result.Code | Should -Be 0
        Should -Invoke New-HuddleShortcut -Times 0 -Exactly
        Should -Invoke Set-UserPathValue -Times 0 -Exactly
    }

    It '-NoLaunch does not start the launcher' {
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        Should -Invoke Start-HuddleLauncher -Times 0 -Exactly
    }

    It 'without -NoLaunch the launcher is started exactly once, after the install' {
        $arguments = $script:OArgs.Clone()
        $arguments.Remove('NoLaunch')
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 0
        Should -Invoke Start-HuddleLauncher -Times 1 -Exactly -ParameterFilter { $LauncherPath -eq $script:OPaths.LauncherPath }
    }

    It 'a launcher that fails to start prints [!!] with a fix but does not fail the install' {
        Mock Start-HuddleLauncher { throw 'cannot start' }
        $arguments = $script:OArgs.Clone()
        $arguments.Remove('NoLaunch')
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 0
        $result.Text | Should -BeLike '*[[]!!] launch*'
        $result.Text | Should -BeLike '*fix:*'
    }

    It 'an interactive session that is signed in prints "Claude: signed in."' {
        Mock Test-InteractiveSession { return $true }
        Mock Invoke-ClaudeAuthStatus { return 0 }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        $result.Text | Should -BeLike '*Claude: signed in.*'
        $result.Text | Should -Not -BeLike '*auth login*'
        $claude = Join-Path $script:OInstall 'tools\acp\node_modules\@anthropic-ai\claude-agent-sdk-win32-x64\claude.exe'
        Should -Invoke Invoke-ClaudeAuthStatus -Times 1 -Exactly -ParameterFilter { $ClaudePath -eq $claude }
    }

    It 'an interactive session that is not signed in prints the F3 instruction and still exits 0' {
        Mock Test-InteractiveSession { return $true }
        Mock Invoke-ClaudeAuthStatus { return 1 }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $claude = Join-Path $script:OInstall 'tools\acp\node_modules\@anthropic-ai\claude-agent-sdk-win32-x64\claude.exe'
        $result.Code | Should -Be 0
        $result.Lines | Should -Contain 'Claude is not signed in yet. Sign in once, then start Agency Huddle:'
        $result.Lines | Should -Contain ('  "' + $claude + '" auth login')
        $result.Lines | Should -Contain '(This opens your browser. Add --console to use API billing instead of a Claude subscription.)'
    }

    It 'a non-interactive session never runs auth status and only prints how to sign in' {
        Mock Test-InteractiveSession { return $false }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        Should -Invoke Invoke-ClaudeAuthStatus -Times 0 -Exactly
        $result.Text | Should -BeLike '*auth login*'
        $result.Text | Should -Not -BeLike '*Claude: signed in.*'
    }

    It 'a failing auth status call never fails the install' {
        Mock Test-InteractiveSession { return $true }
        Mock Invoke-ClaudeAuthStatus { throw 'status exploded' }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 0
        $result.Text | Should -BeLike '*auth login*'
    }

    It 'prints the onboarding prompt with the installed START.md path, after the sign-in note' {
        Mock Test-InteractiveSession { return $true }
        Mock Invoke-ClaudeAuthStatus { return 0 }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $start = Join-Path $script:OInstall 'app\onboarding\START.md'
        $result.Code | Should -Be 0
        $prompt = [array]::IndexOf($result.Lines, ('  Help me set up Agency.Huddle. Read "' + $start + '" and follow it.'))
        $prompt | Should -BeGreaterThan ([array]::IndexOf($result.Lines, 'Claude: signed in.'))
        $result.Lines[$prompt - 1] | Should -BeLike 'Want help setting it up? Paste this into an AI assistant*'
    }

    It 'prints how to start Agency Huddle after the summary' {
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $summary = [array]::IndexOf($result.Lines, 'Agency Huddle 1.2.3 installed.')
        $summary | Should -BeGreaterOrEqual 0
        ($result.Lines[($summary + 1)..($result.Lines.Count - 1)] -join "`n") | Should -BeLike '*huddle*'
    }

    It 'an InstallRoot that is not a Huddle install exits 1 with [!!] and the fix and leaves the folder alone' {
        New-Item -ItemType Directory -Path $script:OInstall | Out-Null
        $precious = Join-Path $script:OInstall 'precious.txt'
        [System.IO.File]::WriteAllText($precious, 'keep me')
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 1
        $result.Text | Should -BeLike '*[[]!!]*'
        $result.Text | Should -BeLike '*fix: choose an empty folder or remove it*'
        [System.IO.File]::ReadAllText($precious) | Should -Be 'keep me'
        Test-Path -LiteralPath ($script:OInstall + '.old') | Should -BeFalse
        Test-Path -LiteralPath ($script:OInstall + '.staging') | Should -BeFalse
    }

    It 'a DataRoot inside the InstallRoot exits 3 with [!!] and fix, before the mutex, and creates nothing' {
        $arguments = $script:OArgs.Clone()
        $arguments.DataRoot = Join-Path $script:OInstall 'data'
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 3
        $result.Text | Should -BeLike '*[[]!!]*'
        $result.Text | Should -BeLike '*fix:*'
        Should -Invoke Enter-InstallerMutex -Times 0 -Exactly
        Test-Path -LiteralPath $script:OInstall | Should -BeFalse
    }

    It 'an InstallRoot inside the DataRoot exits 3 with [!!] and fix, before the mutex, and creates nothing' {
        $arguments = $script:OArgs.Clone()
        $arguments.InstallRoot = Join-Path $script:OData 'app-install'
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 3
        $result.Text | Should -BeLike '*[[]!!]*'
        $result.Text | Should -BeLike '*fix:*'
        Should -Invoke Enter-InstallerMutex -Times 0 -Exactly
        Test-Path -LiteralPath $script:OData | Should -BeFalse
    }

    It 'the same folder for InstallRoot and DataRoot exits 3' {
        $arguments = $script:OArgs.Clone()
        $arguments.DataRoot = $script:OInstall.ToUpperInvariant() + '\'
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 3
        $result.Text | Should -BeLike '*fix:*'
    }

    It 'sibling folders that share a name prefix are not an overlap (the default layout is two siblings)' {
        $arguments = $script:OArgs.Clone()
        $arguments.InstallRoot = Join-Path $script:ORoot 'Agency.Huddle'
        $arguments.DataRoot = Join-Path $script:ORoot 'Agency.Huddle-data'
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 0
    }

    It 'a root on a drive that does not exist exits 3 with [!!] and fix, no stack trace, no mutex' {
        $arguments = $script:OArgs.Clone()
        $arguments.InstallRoot = 'Q:\nodrive\x'
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 3
        $result.Text | Should -BeLike '*[[]!!]*'
        $result.Text | Should -BeLike '*fix:*'
        $result.Text | Should -Not -BeLike '*ScriptStackTrace*'
        Should -Invoke Enter-InstallerMutex -Times 0 -Exactly
    }

    It 'a registry path as the root exits 3' {
        $arguments = $script:OArgs.Clone()
        $arguments.DataRoot = 'HKCU:\Software\x'
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 3
        $result.Text | Should -BeLike '*fix:*'
    }

    It 'a root given by HUDDLE_INSTALL_ROOT is checked too' {
        $saved = $env:HUDDLE_INSTALL_ROOT
        try {
            $env:HUDDLE_INSTALL_ROOT = 'HKCU:\Software\x'
            $arguments = $script:OArgs.Clone()
            $arguments.Remove('InstallRoot')
            $result = Invoke-MainCapture -Arguments $arguments
            $result.Code | Should -Be 3
        }
        finally {
            $env:HUDDLE_INSTALL_ROOT = $saved
        }
    }

    It 'an error while resolving the options exits 3 with [!!] and fix instead of throwing' {
        Mock Resolve-Options { throw 'options exploded' }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 3
        $result.Text | Should -BeLike '*[[]!!]*options exploded*'
        $result.Text | Should -BeLike '*fix:*'
    }

    It 'an error while taking the mutex exits 1 with [!!] and fix instead of throwing' {
        Mock Enter-InstallerMutex { throw 'mutex exploded' }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 1
        $result.Text | Should -BeLike '*[[]!!]*mutex exploded*'
        $result.Text | Should -BeLike '*fix:*'
    }

    It 'releases the mutex when a step throws' {
        Mock Test-Prerequisites { throw 'prerequisites exploded' }
        $result = Invoke-MainCapture -Arguments $script:OArgs
        $result.Code | Should -Be 1
        $script:OReleased | Should -Be 1
    }

    It 'rejects a -Version that is not latest or a version number with exit 3' -TestCases @(
        @{ Bad = '../x' }
        @{ Bad = 'v1.2.3?x=1' }
        @{ Bad = 'v1.2.3#a' }
        @{ Bad = 'v1' }
        @{ Bad = '   ' }
        @{ Bad = 'v1.2.3/../../x' }
    ) {
        param($Bad)
        $arguments = $script:OArgs.Clone()
        $arguments.Version = $Bad
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 3
        $result.Text | Should -BeLike '*[[]!!]*'
        $result.Text | Should -BeLike '*fix: use latest or a version such as v1.2.3*'
        Test-Path -LiteralPath $script:OInstall | Should -BeFalse
    }

    It 'accepts latest and version numbers' -TestCases @(
        @{ Good = 'latest' }
        @{ Good = 'v1.2.3' }
        @{ Good = '1.2.3' }
        @{ Good = 'v1.2.3-rc.1' }
        @{ Good = 'v1.2.3+build.5' }
    ) {
        param($Good)
        $arguments = $script:OArgs.Clone()
        $arguments.Version = $Good
        $arguments.CheckOnly = $true
        $result = Invoke-MainCapture -Arguments $arguments
        $result.Code | Should -Be 0
    }

    It 'rejects a bad HUDDLE_VERSION too' {
        $saved = $env:HUDDLE_VERSION
        try {
            $env:HUDDLE_VERSION = '../x'
            $result = Invoke-MainCapture -Arguments $script:OArgs
            $result.Code | Should -Be 3
        }
        finally {
            $env:HUDDLE_VERSION = $saved
        }
    }
}

Describe 'Invoke-Main entry paths (real child processes)' {
    BeforeAll {
        $installerDir = Split-Path -Parent $ScriptPath
    }

    It 'as a file in Windows PowerShell 5.1 -PurgeData without -Uninstall exits 3' -Skip:$script:NoPs51 {
        $saved = $env:HUDDLE_INSTALL_NO_MAIN
        $env:HUDDLE_INSTALL_NO_MAIN = $null
        try {
            $null = & $Ps51Path -NoProfile -File $ScriptPath -PurgeData -BaseUrl $installerDir
            $LASTEXITCODE | Should -Be 3
        }
        finally {
            $env:HUDDLE_INSTALL_NO_MAIN = $saved
        }
    }

    It 'under iex in Windows PowerShell 5.1 -PurgeData without -Uninstall sets LASTEXITCODE 3 and the session survives' -Skip:$script:NoPs51 {
        $quotedDir = $installerDir.Replace("'", "''")
        $quotedScript = $ScriptPath.Replace("'", "''")
        $command = "Remove-Item Env:HUDDLE_INSTALL_NO_MAIN -ErrorAction SilentlyContinue; `$env:HUDDLE_PURGE_DATA='1'; `$env:HUDDLE_BASE_URL='$quotedDir'; iex ([IO.File]::ReadAllText('$quotedScript')) | Out-Null; 'ALIVE:' + `$LASTEXITCODE + ' EAP:' + `$ErrorActionPreference"
        $output = (& $Ps51Path -NoProfile -Command $command) -join "`n"
        $output | Should -Match 'ALIVE:3 EAP:Continue'
    }
}

Describe 'Test-UrlReachable SecurityProtocol' {
    It 'puts the session SecurityProtocol back after it probed a URL' {
        Mock Invoke-WebRequest { }
        $saved = [Net.ServicePointManager]::SecurityProtocol
        try {
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls
            Test-UrlReachable -Url 'https://example.invalid/' | Should -BeTrue
            [Net.ServicePointManager]::SecurityProtocol | Should -Be ([Net.SecurityProtocolType]::Tls)
        }
        finally {
            [Net.ServicePointManager]::SecurityProtocol = $saved
        }
    }
}

Describe 'Release-time repository replacement' {
    BeforeAll {
        $rawText = [IO.File]::ReadAllText($ScriptPath)
        $literal = '__HUDDLE_' + 'REPO__'
        # Runs a child Windows PowerShell that dot-sources a script with the guard on and resolves one asset.
        function Get-ResolvedLocation {
            param([string]$Path)
            $quoted = $Path.Replace("'", "''")
            $command = "`$env:HUDDLE_INSTALL_NO_MAIN='1'; Remove-Item Env:HUDDLE_REPO -ErrorAction SilentlyContinue; . '$quoted'; try { 'RESULT:' + (Resolve-AssetSource -Name 'x.zip' -Version 'latest').Location } catch { 'THROWN:' + `$_.Exception.Message }"
            return (& $Ps51Path -NoProfile -Command $command) -join "`n"
        }
    }

    It 'the placeholder literal appears exactly once in the file' {
        ([regex]::Matches($rawText, [regex]::Escape($literal))).Count | Should -Be 1
    }

    It 'a copy with the placeholder replaced as the release workflow does resolves latest downloads' -Skip:$script:NoPs51 {
        $copy = Join-Path $TestDrive 'install-replaced.ps1'
        [IO.File]::WriteAllText($copy, $rawText.Replace($literal, 'owner/repo'), [Text.Encoding]::ASCII)
        $output = Get-ResolvedLocation -Path $copy
        $output | Should -Match 'RESULT:https://github.com/owner/repo/releases/latest/download/x.zip'
        $output | Should -Not -Match 'THROWN'
    }

    It 'the unreplaced original still refuses to run without a base URL or repository' -Skip:$script:NoPs51 {
        $output = Get-ResolvedLocation -Path $ScriptPath
        $output | Should -Match 'THROWN:.*release'
    }
}

Describe 'Running as a file or through iex' {
    BeforeAll {
        $installerDir = Split-Path -Parent $ScriptPath
    }

    It 'under iex in Windows PowerShell 5.1 the session survives and LASTEXITCODE is set' -Skip:$script:NoPs51 {
        $quotedDir = $installerDir.Replace("'", "''")
        $quotedScript = $ScriptPath.Replace("'", "''")
        $command = "Remove-Item Env:HUDDLE_INSTALL_NO_MAIN -ErrorAction SilentlyContinue; `$env:HUDDLE_CHECK_ONLY='1'; `$env:HUDDLE_BASE_URL='$quotedDir'; iex ([IO.File]::ReadAllText('$quotedScript')); 'ALIVE:' + `$LASTEXITCODE"
        $output = (& $Ps51Path -NoProfile -Command $command) -join "`n"
        $output | Should -Match 'ALIVE:0'
    }

    It 'under iex a failed check sets LASTEXITCODE 2 or 3 and still survives' -Skip:$script:NoPs51 {
        $quotedScript = $ScriptPath.Replace("'", "''")
        $command = "Remove-Item Env:HUDDLE_INSTALL_NO_MAIN -ErrorAction SilentlyContinue; `$env:HUDDLE_CHECK_ONLY='1'; `$env:HUDDLE_BASE_URL='C:\no\such\folder'; iex ([IO.File]::ReadAllText('$quotedScript')); 'ALIVE:' + `$LASTEXITCODE"
        $output = (& $Ps51Path -NoProfile -Command $command) -join "`n"
        $output | Should -Match 'ALIVE:3'
    }

    It 'under iex leaves ErrorActionPreference and strict mode of the session untouched' -Skip:$script:NoPs51 {
        $quotedDir = $installerDir.Replace("'", "''")
        $quotedScript = $ScriptPath.Replace("'", "''")
        $command = "Remove-Item Env:HUDDLE_INSTALL_NO_MAIN -ErrorAction SilentlyContinue; `$env:HUDDLE_CHECK_ONLY='1'; `$env:HUDDLE_BASE_URL='$quotedDir'; iex ([IO.File]::ReadAllText('$quotedScript')) | Out-Null; 'EAP:' + `$ErrorActionPreference; try { `$null = `$notDefinedAnywhere; 'STRICT:OK' } catch { 'STRICT:FAIL' }"
        $output = (& $Ps51Path -NoProfile -Command $command) -join "`n"
        $output | Should -Match 'EAP:Continue'
        $output | Should -Match 'STRICT:OK'
    }

    It 'under iex leaves no huddleExitCode variable behind in the session' -Skip:$script:NoPs51 {
        $quotedDir = $installerDir.Replace("'", "''")
        $quotedScript = $ScriptPath.Replace("'", "''")
        $command = "Remove-Item Env:HUDDLE_INSTALL_NO_MAIN -ErrorAction SilentlyContinue; `$env:HUDDLE_CHECK_ONLY='1'; `$env:HUDDLE_BASE_URL='$quotedDir'; iex ([IO.File]::ReadAllText('$quotedScript')) | Out-Null; 'LEAK:' + [bool](Get-Variable huddleExitCode -ErrorAction SilentlyContinue)"
        $output = (& $Ps51Path -NoProfile -Command $command) -join "`n"
        $output | Should -Match 'LEAK:False'
    }

    It 'under iex adds no variable to the session apart from LASTEXITCODE (script-scope names do not persist)' -Skip:$script:NoPs51 {
        $quotedDir = $installerDir.Replace("'", "''")
        $quotedScript = $ScriptPath.Replace("'", "''")
        $command = "Remove-Item Env:HUDDLE_INSTALL_NO_MAIN -ErrorAction SilentlyContinue; `$env:HUDDLE_CHECK_ONLY='1'; `$env:HUDDLE_BASE_URL='$quotedDir'; `$before = @(Get-Variable | ForEach-Object Name); iex ([IO.File]::ReadAllText('$quotedScript')) | Out-Null; 'ADDED:' + ((@(Get-Variable | ForEach-Object Name) | Where-Object { `$before -notcontains `$_ } | Sort-Object) -join ',')"
        $output = (& $Ps51Path -NoProfile -Command $command) -join "`n"
        $output | Should -Match 'ADDED:'
        $added = (($output -split "`n" | Where-Object { $_ -like 'ADDED:*' } | Select-Object -First 1) -replace '^ADDED:', '').Trim()
        $allowed = @('before', 'LASTEXITCODE')
        $unexpected = @($added -split ',' | Where-Object { $_ -and ($allowed -notcontains $_) })
        $unexpected | Should -BeNullOrEmpty
    }

    It 'under iex removes every function the script defined, so the session keeps only its own' -Skip:$script:NoPs51 {
        $quotedDir = $installerDir.Replace("'", "''")
        $quotedScript = $ScriptPath.Replace("'", "''")
        $command = "Remove-Item Env:HUDDLE_INSTALL_NO_MAIN -ErrorAction SilentlyContinue; `$env:HUDDLE_CHECK_ONLY='1'; `$env:HUDDLE_BASE_URL='$quotedDir'; `$fnBefore = @((Get-ChildItem Function:).Name); iex ([IO.File]::ReadAllText('$quotedScript')) | Out-Null; 'STEP:' + [bool](Get-Command Write-Step -ErrorAction SilentlyContinue); 'APP:' + [bool](Get-Command Install-App -ErrorAction SilentlyContinue); 'MAIN:' + [bool](Get-Command Invoke-Main -ErrorAction SilentlyContinue); 'LEFT:' + ((@((Get-ChildItem Function:).Name) | Where-Object { `$fnBefore -notcontains `$_ } | Sort-Object) -join ',')"
        $output = (& $Ps51Path -NoProfile -Command $command) -join "`n"
        $output | Should -Match 'STEP:False'
        $output | Should -Match 'APP:False'
        $output | Should -Match 'MAIN:False'
        # Functions a module autoloaded during the run are not ours: only the script's own names must be gone.
        $ours = @([regex]::Matches([IO.File]::ReadAllText($ScriptPath), '(?m)^function ([A-Za-z0-9-]+)') | ForEach-Object { $_.Groups[1].Value })
        $ours.Count | Should -BeGreaterThan 50
        $leftLine = @($output -split "`n" | Where-Object { $_ -like 'LEFT:*' })[0]
        $left = @(($leftLine -replace '^LEFT:', '').Trim() -split ',' | Where-Object { $_ })
        @($left | Where-Object { $ours -contains $_ }) | Should -BeNullOrEmpty
    }

    It 'under iex inside a wrapper script the functions are gone as well and the wrapper survives' -Skip:$script:NoPs51 {
        $wrapper = Join-Path ([System.IO.Path]::GetTempPath()) ('huddle-wrapper-fn-' + [guid]::NewGuid().ToString('N') + '.ps1')
        $quotedDir = $installerDir.Replace("'", "''")
        $quotedScript = $ScriptPath.Replace("'", "''")
        $lines = @(
            'Remove-Item Env:HUDDLE_INSTALL_NO_MAIN -ErrorAction SilentlyContinue',
            "`$env:HUDDLE_CHECK_ONLY = '1'",
            "`$env:HUDDLE_BASE_URL = '$quotedDir'",
            "iex ([IO.File]::ReadAllText('$quotedScript')) | Out-Null",
            "'WRAPPER-STEP:' + [bool](Get-Command Write-Step -ErrorAction SilentlyContinue)",
            "'WRAPPER-SNAP:' + [bool](Get-Variable huddleFunctionSnapshot -ErrorAction SilentlyContinue)"
        )
        [System.IO.File]::WriteAllText($wrapper, ($lines -join "`r`n"), [System.Text.Encoding]::ASCII)
        try {
            $output = (& $Ps51Path -NoProfile -ExecutionPolicy Bypass -File $wrapper) -join "`n"
            $output | Should -Match 'WRAPPER-STEP:False'
            $output | Should -Match 'WRAPPER-SNAP:False'
        }
        finally {
            Remove-Item -LiteralPath $wrapper -Force -ErrorAction SilentlyContinue
        }
    }

    It 'dot-sourced with HUDDLE_INSTALL_NO_MAIN the functions stay and no snapshot variable is created' -Skip:$script:NoPs51 {
        $quotedScript = $ScriptPath.Replace("'", "''")
        $command = "`$env:HUDDLE_INSTALL_NO_MAIN='1'; . '$quotedScript'; 'APP:' + [bool](Get-Command Install-App -ErrorAction SilentlyContinue); 'SNAP:' + [bool](Get-Variable huddleFunctionSnapshot -ErrorAction SilentlyContinue)"
        $output = (& $Ps51Path -NoProfile -Command $command) -join "`n"
        $output | Should -Match 'APP:True'
        $output | Should -Match 'SNAP:False'
    }

    It 'Invoke-Download in Windows PowerShell 5.1 puts the session SecurityProtocol back' -Skip:$script:NoPs51 {
        $quotedScript = $ScriptPath.Replace("'", "''")
        $command = "`$env:HUDDLE_INSTALL_NO_MAIN='1'; . '$quotedScript'; function Invoke-WebRequest { }; [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls; Invoke-Download -Url 'https://example.invalid/x' -OutFile 'x'; 'PROTO:' + [Net.ServicePointManager]::SecurityProtocol"
        $output = (& $Ps51Path -NoProfile -Command $command) -join "`n"
        $output | Should -Match 'PROTO:Tls\s*($|\n)'
    }

    It 'as a file in Windows PowerShell 5.1 -CheckOnly exits 0' -Skip:$script:NoPs51 {
        $saved = $env:HUDDLE_INSTALL_NO_MAIN
        $env:HUDDLE_INSTALL_NO_MAIN = $null
        try {
            $null = & $Ps51Path -NoProfile -File $ScriptPath -CheckOnly -BaseUrl $installerDir
            $LASTEXITCODE | Should -Be 0
        }
        finally {
            $env:HUDDLE_INSTALL_NO_MAIN = $saved
        }
    }

    It 'inside a wrapper script that runs iex the wrapper survives (exit is not called)' -Skip:$script:NoPs51 {
        $wrapper = Join-Path ([System.IO.Path]::GetTempPath()) ('huddle-wrapper-' + [guid]::NewGuid().ToString('N') + '.ps1')
        $quotedDir = $installerDir.Replace("'", "''")
        $quotedScript = $ScriptPath.Replace("'", "''")
        $lines = @(
            'Remove-Item Env:HUDDLE_INSTALL_NO_MAIN -ErrorAction SilentlyContinue',
            "`$env:HUDDLE_CHECK_ONLY = '1'",
            "`$env:HUDDLE_BASE_URL = '$quotedDir'",
            "iex ([IO.File]::ReadAllText('$quotedScript')) | Out-Null",
            "'WRAPPER-ALIVE:' + `$LASTEXITCODE"
        )
        [System.IO.File]::WriteAllText($wrapper, ($lines -join "`r`n"), [System.Text.Encoding]::ASCII)
        try {
            $output = (& $Ps51Path -NoProfile -ExecutionPolicy Bypass -File $wrapper) -join "`n"
            $output | Should -Match 'WRAPPER-ALIVE:0'
        }
        finally {
            Remove-Item -LiteralPath $wrapper -Force -ErrorAction SilentlyContinue
        }
    }

    It 'as a file in Windows PowerShell 5.1 a bad BaseUrl exits 3' -Skip:$script:NoPs51 {
        $saved = $env:HUDDLE_INSTALL_NO_MAIN
        $env:HUDDLE_INSTALL_NO_MAIN = $null
        try {
            $null = & $Ps51Path -NoProfile -File $ScriptPath -CheckOnly -BaseUrl 'C:\no\such\folder'
            $LASTEXITCODE | Should -Be 3
        }
        finally {
            $env:HUDDLE_INSTALL_NO_MAIN = $saved
        }
    }
}
