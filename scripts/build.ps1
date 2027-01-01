[CmdletBinding()]
param([string]$ChaosGateFramework)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$work = Join-Path $root ("artifacts/build-" + [guid]::NewGuid().ToString('N'))
$package = Join-Path $work 'Twilight Key Companion'
$verify = Join-Path $work 'verify'
New-Item -ItemType Directory -Path $package, $verify | Out-Null

function Invoke-BuildDotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE)" }
}

Push-Location $root
try {
    Invoke-BuildDotnet publish src/Companion/Companion.csproj --configuration Release --output $package
    $app = Join-Path $package 'Twilight Key Companion.exe'
    $test = Start-Process -FilePath $app -ArgumentList ('--verify "' + $verify + '"') -WindowStyle Hidden -PassThru
    if (-not $test.WaitForExit(90000)) { $test.Kill(); throw 'Companion verification timed out.' }
    Get-Content -LiteralPath (Join-Path $verify 'verification.txt')
    if ($test.ExitCode -ne 0) { throw 'Companion verification failed.' }
    if ($ChaosGateFramework) {
        $fw = (Resolve-Path -LiteralPath $ChaosGateFramework).Path
        Invoke-BuildDotnet build src/EpitaphLog/Tests/Tests.csproj -c Release "-p:ChaosGateFramework=$fw"
        Invoke-BuildDotnet src/EpitaphLog/Tests/bin/Release/net8.0-windows/Tests.dll
        $dir = Join-Path $package 'EpitaphLog'
        New-Item -ItemType Directory -Path $dir | Out-Null
        $bin = 'src/EpitaphLog/Plugin/bin/Release/net8.0-windows'
        Copy-Item -LiteralPath "$bin/EpitaphLog.dll","$bin/plugin.json" -Destination $dir
    }
    Copy-Item -LiteralPath 'LICENSE','NOTICE.md','INSTALL.md' -Destination $package
    $notice = Join-Path $package 'runtime-notices'
    New-Item -ItemType Directory -Path $notice | Out-Null
    $assets = Get-Content 'src/Companion/obj/project.assets.json' -Raw | ConvertFrom-Json
    $packages = ($assets.packageFolders.PSObject.Properties.Name | Select-Object -First 1)
    foreach ($id in 'microsoft.netcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64','system.io.ports') {
        $dep = $assets.libraries.PSObject.Properties.Name | Where-Object {$_ -like "$id/*"} | Select-Object -First 1
        if (!$dep) {
            $dep = $assets.project.frameworks.PSObject.Properties.Value.downloadDependencies | Where-Object {$_.name -eq $id} | Select-Object -First 1
            if (!$dep) { continue }
            $dep = $id + '/' + ($dep.version -replace '^[\[\(]','' -split ',')[0]
        }
        $folder = Join-Path $packages $dep
        Get-ChildItem -LiteralPath $folder -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)' | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $notice ($id+'-'+$_.Name))
        }
    }
    if (!(Test-Path (Join-Path $notice 'microsoft.netcore.app.runtime.win-x64-LICENSE.TXT'))) {throw 'Missing runtime license.'}
    $suffix = if ($ChaosGateFramework) {'win-x64'} else {'desktop-only-win-x64'}
    $zip = Join-Path $work "Twilight-Key-Companion-$suffix.zip"
    Compress-Archive -LiteralPath $package -DestinationPath $zip -CompressionLevel Fastest
    $sum = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$sum  $(Split-Path $zip -Leaf)" | Set-Content (Join-Path $work 'SHA256SUMS.txt') -Encoding ascii
    Write-Host "Package: $zip"
} finally { Pop-Location }
