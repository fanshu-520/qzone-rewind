#Requires -Version 7.2
[CmdletBinding()]
param(
    [switch]$TestLaunch,
    [string]$LocalSource
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repo = Split-Path -Parent $PSScriptRoot
Push-Location $repo
try {
    $version = ([xml](Get-Content -LiteralPath 'Directory.Build.props' -Raw)).Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid project version' }
    if ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -ne "v$version") {
        throw 'Release tag does not match the project version.'
    }
    $name = "QzoneRewind-$version-win-x64"
    $out = Join-Path $repo 'artifacts'
    $stage = Join-Path $out ("stage-" + [Guid]::NewGuid().ToString('N'))
    $build = Join-Path $stage 'publish'
    $bundle = Join-Path $stage $name
    $licenses = Join-Path $bundle 'licenses'
    New-Item -ItemType Directory -Path $licenses -Force | Out-Null

    $options = @(
        'publish', 'src/Rewind.Desktop/Rewind.Desktop.csproj', '-c', 'Release',
        '-r', 'win-x64', '--self-contained', 'true', '-o', $build, '-m:1',
        '-p:NuGetLockFilePath=obj/package-publish.lock.json',
        '-p:PublishSingleFile=true', '-p:PublishTrimmed=false',
        '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true',
        '-p:DebugType=none', '-p:TreatWarningsAsErrors=true'
    )
    if ($LocalSource) {
        # Optional offline package mirror. Normal releases use NuGet and audit during restore.
        $options += @('--source', (Resolve-Path -LiteralPath $LocalSource).Path, '-p:NuGetAudit=false')
    }
    & dotnet @options
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
    $exe = Join-Path $bundle 'QzoneRewind.exe'
    Copy-Item -LiteralPath (Join-Path $build 'QzoneRewind.exe') -Destination $exe
    Copy-Item -LiteralPath 'docs/使用指南.md' -Destination (Join-Path $bundle '使用指南.txt')
    Copy-Item -LiteralPath 'COPYRIGHT' -Destination (Join-Path $bundle 'COPYRIGHT.txt')

    $assets = Get-Content -Raw -LiteralPath 'src/Rewind.Desktop/obj/project.assets.json' | ConvertFrom-Json -AsHashtable
    $packages = $assets.project.restore.packagesPath
    $webview = @($assets.libraries.Keys | Where-Object { $_ -like 'Microsoft.Web.WebView2/*' })
    if ($webview.Count -ne 1) { throw 'WebView2 version missing or ambiguous.' }
    $web = Join-Path $packages $assets.libraries[$webview[0]].path
    $runtime = @($assets.project.frameworks.Values.downloadDependencies |
        Where-Object { $_.name -eq 'Microsoft.NETCore.App.Runtime.win-x64' })
    if ($runtime.Count -ne 1 -or $runtime[0].version -notmatch '^\[(\d+\.\d+\.\d+)') {
        throw 'Could not identify the runtime license.'
    }
    $framework = $Matches[1]
    $core = Join-Path $packages "microsoft.netcore.app.runtime.win-x64/$framework"
    $desktop = Join-Path $packages "microsoft.windowsdesktop.app.runtime.win-x64/$framework"
    Copy-Item -LiteralPath (Join-Path $web 'LICENSE.txt') -Destination (Join-Path $licenses 'WebView2-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $web 'NOTICE.txt') -Destination (Join-Path $licenses 'WebView2-NOTICE.txt')
    Copy-Item -LiteralPath (Join-Path $core 'LICENSE.TXT') -Destination (Join-Path $licenses 'dotnet-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $core 'THIRD-PARTY-NOTICES.TXT') -Destination (Join-Path $licenses 'dotnet-NOTICES.txt')
    Copy-Item -LiteralPath (Join-Path $desktop 'LICENSE') -Destination (Join-Path $licenses 'WindowsDesktop-LICENSE.txt')

    if ($TestLaunch) {
        $app = Start-Process -FilePath $exe -ArgumentList '--self-check' -WindowStyle Hidden -Wait -PassThru
        if ($app.ExitCode -ne 0) { throw "Portable launch test failed with exit code $($app.ExitCode)" }
    }
    $zip = Join-Path $out "$name.zip"
    Compress-Archive -LiteralPath $bundle -DestinationPath $zip -CompressionLevel Optimal -Force
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$zip.sha256" -Value "$hash  $name.zip" -Encoding ascii
    Write-Output "OK $name.zip  $hash"
}
finally {
    Pop-Location
}
