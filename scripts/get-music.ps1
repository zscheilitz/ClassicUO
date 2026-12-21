<#
Gives the client the original Ultima Online music, as played on a Roland SCC-1 and recorded
by the Dor Lomin Digital Music Archive: https://dor-lomin.com/archive/ultima/musicarchive/uo/

    irm https://raw.githubusercontent.com/zscheilitz/ClassicUO/main/scripts/get-music.ps1 | iex

It puts Music.txt and a DorLomin folder beside cuo.exe. The client looks for Music.txt there
by itself, so there is nothing to set. Tracks already fetched are kept: if it is stopped half
way, run it again.

    -Client   the folder cuo.exe is in (default: where install-windows.ps1 puts it)
    -Pause    seconds between tracks. The archive's robots.txt asks for 10.
#>
param(
    [string]$Client = (Join-Path $HOME 'ClassicUO\client'),
    [int]$Pause = 10,
    [string]$Archive = 'https://dor-lomin.com/archive/ultima/musicarchive/uo/',
    [string]$Config = 'https://raw.githubusercontent.com/zscheilitz/ClassicUO/main/music/Music.txt'
)

& {
    $ErrorActionPreference = 'Stop'

    try {
        $ProgressPreference = 'SilentlyContinue'   # the progress bar slows a download tenfold

        if (-not (Test-Path (Join-Path $Client 'cuo.exe'))) {
            throw "There is no cuo.exe in $Client. Name the folder it is in with -Client."
        }

        Write-Host "`n== Music" -ForegroundColor Cyan
        $list = Join-Path $Client 'Music.txt'
        $folder = Join-Path $Client 'DorLomin'
        New-Item -ItemType Directory -Force $folder | Out-Null

        if (Test-Path $list) { Write-Host 'Keeping the Music.txt that is there' }
        else { Invoke-WebRequest $Config -OutFile $list -UseBasicParsing }

        # What Music.txt asks for, out of what the archive has.
        $wanted = Get-Content $list | ForEach-Object { if ($_ -match '^\s*\d+\s+"?([^"\s]+)') { $Matches[1] } } | Select-Object -Unique
        $page = (Invoke-WebRequest $Archive -UseBasicParsing).Content
        $has = [regex]::Matches($page, 'mp3/([\w-]+)\.mp3', 'IgnoreCase') | ForEach-Object { $_.Groups[1].Value }
        $tracks = @($wanted | Where-Object { $has -contains $_ })
        $todo = @($tracks | Where-Object { -not (Test-Path (Join-Path $folder "$_.mp3")) })
        if (-not $tracks) { throw "No tracks were found at $Archive. The README says how to fetch them by hand." }

        if ($todo -and $Pause) {
            Write-Host ("Fetching {0} tracks, about {1} minutes: the archive asks for {2} seconds between them. You can play meanwhile." -f $todo.Count, [math]::Ceiling($todo.Count * $Pause / 60), $Pause)
        }

        $failed = @()
        for ($i = 0; $i -lt $todo.Count; $i++) {
            Start-Sleep $Pause
            $name = $todo[$i]
            $part = Join-Path $folder "$name.part"
            try {
                Invoke-WebRequest "$($Archive)mp3/$name.mp3" -OutFile $part -UseBasicParsing
                $head = New-Object byte[] 3
                $file = [IO.File]::OpenRead((Resolve-Path $part))
                $null = $file.Read($head, 0, 3)
                $file.Close()
                if (-not ($head[0] -eq 0xFF -or [Text.Encoding]::ASCII.GetString($head) -eq 'ID3')) { throw 'not an MP3' }
                Move-Item $part (Join-Path $folder "$name.mp3") -Force
                Write-Host ("  {0}/{1}  {2}" -f ($i + 1), $todo.Count, $name)
            }
            catch {
                Remove-Item $part -ErrorAction SilentlyContinue
                $failed += $name
                Write-Host "  $name failed: $($_.Exception.Message)" -ForegroundColor Yellow
            }
        }

        if ($failed) { Write-Host "$($failed.Count) track(s) did not come. Run this again to fetch just those." -ForegroundColor Yellow }
        Write-Host "$($tracks.Count - $failed.Count) of $($tracks.Count) tracks in $folder. Restart the client to hear them." -ForegroundColor Green
    }
    catch {
        # One plain line, not a listing of this script.
        Write-Host "`n$($_.Exception.Message)" -ForegroundColor Red
    }
}
