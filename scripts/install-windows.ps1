<#
Installs this fork of ClassicUO on Windows 11, or updates it: run it again.

    irm https://raw.githubusercontent.com/zscheilitz/ClassicUO/main/scripts/install-windows.ps1 | iex

It finds your Ultima Online folder, installs Git and the .NET 10 SDK with winget if they are
missing, downloads and builds the client, puts a shortcut on the desktop, and fetches the
music (get-music.ps1). Your settings and profiles are left alone by an update.

    -Folder   where to put it (default: ClassicUO in your user folder)
    -Shard    the server to play on, as host or host,port
    -UO       your Ultima Online folder, if it is not found by itself
    -NoMusic  leave the music as it is
#>
param(
    [string]$Folder = (Join-Path $HOME 'ClassicUO'),
    [string]$Shard,
    [string]$UO,
    [switch]$NoMusic,
    [string]$Shortcut = (Join-Path ([Environment]::GetFolderPath('Desktop')) 'ClassicUO fork.lnk'),
    [string]$From = 'https://github.com/zscheilitz/ClassicUO.git'
)

# In a scope of its own, so that nothing here is left behind in the window it was pasted into.
& {
    $ErrorActionPreference = 'Stop'

    try {
        function Step($text) { Write-Host "`n== $text" -ForegroundColor Cyan }

        function Find-UO {
            $places = @(
                foreach ($key in 'HKLM:\SOFTWARE\WOW6432Node\Electronic Arts\EA Games\Ultima Online Classic',
                                 'HKLM:\SOFTWARE\Electronic Arts\EA Games\Ultima Online Classic') {
                    (Get-ItemProperty $key -ErrorAction SilentlyContinue).InstallDir
                }
                Join-Path ${env:ProgramFiles(x86)} 'Electronic Arts\Ultima Online Classic'
            )
            $places | Where-Object { $_ -and (Test-Path (Join-Path $_ 'tiledata.mul')) } | Select-Object -First 1
        }

        # Runs a program and stops if it fails.
        function Run {
            $exe, $rest = $args
            & $exe @rest
            if ($LASTEXITCODE -ne 0) { throw "$exe failed (exit code $LASTEXITCODE). The lines above say why." }
        }

        function Get-Tool($name, $id) {
            if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
                throw "$name is missing, and so is winget, which would install it. Get 'App Installer' from the Microsoft Store and run this again."
            }
            Write-Host "Installing $name (Windows may ask for permission)"
            Run winget install --id $id -e --source winget --accept-package-agreements --accept-source-agreements
            $env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
        }

        function Test-Sdk { (Get-Command dotnet -ErrorAction SilentlyContinue) -and ((dotnet --list-sdks) -match '^10\.') }

        Step 'Ultima Online'
        if (-not $UO) { $UO = Find-UO }
        while (-not $UO -or -not (Test-Path (Join-Path $UO 'tiledata.mul'))) {
            Write-Host 'No Ultima Online Classic client found. Install it from https://uo.com/client-download/ and open it once so it patches.'
            $UO = (Read-Host 'If it is installed, paste its folder (Enter to stop)').Trim('" ')
            if (-not $UO) { return }
        }
        Write-Host "Using $UO"

        Step 'Git and the .NET 10 SDK'
        if (-not (Get-Command git -ErrorAction SilentlyContinue)) { Get-Tool 'Git' 'Git.Git' }
        if (-not (Test-Sdk)) { Get-Tool 'the .NET 10 SDK' 'Microsoft.DotNet.SDK.10' }
        if (-not (Test-Sdk)) { throw 'The .NET 10 SDK is installed but not found yet. Open a new PowerShell window and run this again.' }
        Write-Host 'Ready'

        $source = Join-Path $Folder 'source'
        $client = Join-Path $Folder 'client'
        $exe = Join-Path $client 'cuo.exe'

        if (Get-Process cuo -ErrorAction SilentlyContinue | Where-Object Path -eq $exe) {
            throw 'The client is running. Close it and run this again. If you see no window, end cuo.exe in Task Manager.'
        }

        Step 'Downloading the client'
        if (Test-Path (Join-Path $source '.git')) {
            Run git -C $source pull --ff-only
            Run git -C $source submodule update --init --recursive --depth 1
        }
        else {
            Run git clone --depth 1 --recurse-submodules --shallow-submodules $From $source
        }

        # The JIT build: the ahead-of-time one needs the Visual C++ build tools as well.
        Step 'Building it (a few minutes the first time)'
        Run dotnet publish (Join-Path $source 'src\ClassicUO.Client') -c Release -r win-x64 --self-contained false '-p:PublishAot=false' -o $client -v quiet -nologo '-clp:ErrorsOnly'

        Step 'Settings'
        $settings = Join-Path $client 'settings.json'
        $new = -not (Test-Path $settings)
        if ($new -and -not $Shard) { $Shard = (Read-Host 'Server to play on, as host or host,port (Enter for this computer)').Trim() }
        if ($new) {
            # Direct3D 11 (3), which every Windows 11 machine has. Left to choose, the client may
            # take Vulkan, and with some AMD drivers that freezes before the window is drawn.
            $text = "{`n  `"ip`": `"127.0.0.1`",`n  `"port`": 2593,`n  `"force_driver`": 3,`n  `"ultimaonlinedirectory`": `"$($UO.Replace('\', '\\'))`"`n}`n"
        }
        else { $text = [IO.File]::ReadAllText($settings) }
        if ($Shard) {
            $address, $port = $Shard -split '[,:\s]+'
            if (-not $port) { $port = 2593 }
            $text = $text -replace '"ip":\s*"[^"]*"', "`"ip`": `"$address`"" -replace '"port":\s*"?\d+"?', "`"port`": $port"
        }
        if ($new -or $Shard) { [IO.File]::WriteAllText($settings, $text) }
        Write-Host $settings

        $link = (New-Object -ComObject WScript.Shell).CreateShortcut($Shortcut)
        $link.TargetPath = $exe
        $link.WorkingDirectory = $client
        $link.Save()
        Write-Host "`nInstalled. Start it with '$([IO.Path]::GetFileNameWithoutExtension($Shortcut))' on the desktop." -ForegroundColor Green

        if (-not $NoMusic) {
            $list = Join-Path $client 'Music.txt'
            if (-not (Test-Path $list)) { Copy-Item (Join-Path $source 'music\Music.txt') $list }

            # As text, so that it runs where script files are not allowed to.
            & ([scriptblock]::Create([IO.File]::ReadAllText((Join-Path $source 'scripts\get-music.ps1')))) -Client $client
        }
    }
    catch {
        # One plain line, not a listing of this script.
        Write-Host "`n$($_.Exception.Message)" -ForegroundColor Red
    }
}
