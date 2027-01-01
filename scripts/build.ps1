[CmdletBinding()]
param([string]$ElectronDist, [switch]$ArtifactDirectory)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'out'
New-Item $out -ItemType Directory -Force | Out-Null
$version = '45.8.3'
if (-not $ElectronDist) {
    $archive = "electron-v$version-win32-x64.zip"
    $base = "https://github.com/electron/electron/releases/download/v$version"
    $download = Join-Path $out $archive
    $sums = (Invoke-WebRequest -UseBasicParsing "$base/SHASUMS256.txt").Content
    if ($sums -is [byte[]]) { $sums = [Text.Encoding]::UTF8.GetString($sums) }
    $pattern = '^([a-fA-F0-9]{64})\s+\*?' + [regex]::Escape($archive) + '\s*$'
    $hashLine = [regex]::Match($sums, $pattern, [Text.RegularExpressions.RegexOptions]::Multiline)
    if (-not $hashLine.Success) { throw 'Electron checksum missing.' }
    if (-not (Test-Path $download)) { Invoke-WebRequest -UseBasicParsing "$base/$archive" -OutFile $download }
    if ((Get-FileHash $download -Algorithm SHA256).Hash -ne $hashLine.Groups[1].Value) { throw 'Electron checksum mismatch.' }
    $ElectronDist = Join-Path $out ("electron-" + [guid]::NewGuid().ToString('N'))
    Expand-Archive -LiteralPath $download -DestinationPath $ElectronDist
}
$exeName = if (Test-Path (Join-Path $ElectronDist 'electron.exe')) {'electron.exe'} else {'SDVG.exe'}
if (-not (Test-Path (Join-Path $ElectronDist $exeName))) { throw 'Invalid Electron distribution.' }
$actual = (Get-Item (Join-Path $ElectronDist $exeName)).VersionInfo.ProductVersion
if ($actual -ne $version) { throw "Expected Electron $version; found $actual." }
$scratch = Join-Path $out ("build-" + [guid]::NewGuid().ToString('N'))
$dest = Join-Path $scratch 'SDVGlauncher'
New-Item $dest -ItemType Directory -Force | Out-Null
Get-ChildItem -LiteralPath $ElectronDist -Force | Where-Object Name -ne 'resources' | Copy-Item -Destination $dest -Recurse
if ($exeName -ne 'SDVG.exe') { Rename-Item -LiteralPath (Join-Path $dest $exeName) -NewName SDVG.exe }
$app = Join-Path $dest 'resources\app'
New-Item $app -ItemType Directory -Force | Out-Null
Get-ChildItem (Join-Path $root 'desktop') -File | Where-Object Extension -ne '.cs' | Copy-Item -Destination $app
Copy-Item -LiteralPath (Join-Path $root 'THIRD-PARTY-NOTICES.txt') -Destination $dest
$backend = Join-Path $app 'backend'
$env:DOTNET_CLI_HOME = Join-Path $out '.dotnet-home'
$env:NUGET_PACKAGES = Join-Path $out '.nuget'
& dotnet publish (Join-Path $root 'SDVGLauncher\SDVGLauncher.csproj') -c Release -m:1 -r win-x64 --self-contained true -o $backend
if ($LASTEXITCODE -ne 0) { throw 'Backend build failed.' }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$iconPath = Join-Path $root 'SDVGLauncher\Assets\icon.ico'
$nativePortrait = Join-Path $root 'SDVGLauncher\Assets\icon.png'
if ((Get-FileHash (Join-Path $app 'logo.png')).Hash -ne (Get-FileHash $nativePortrait).Hash) { throw 'Launcher portrait sources differ.' }
$iconTool = Join-Path $scratch 'windows-icon-tool.exe'
& $csc /nologo /target:exe "/out:$iconTool" (Join-Path $root 'scripts\windows-icon.cs')
if ($LASTEXITCODE -ne 0) { throw 'Windows icon helper build failed.' }
if ($env:CI -eq 'true') {
    Write-Output 'Testing app before embedding EXE resources.'
    & (Join-Path $root 'scripts\smoke-packaged.ps1') -LauncherDirectory $dest
}
& $iconTool (Join-Path $dest 'SDVG.exe') $iconPath
if ($LASTEXITCODE -ne 0) { throw 'Windows launcher icon was not embedded.' }
Remove-Item -LiteralPath $iconTool
Copy-Item -LiteralPath $iconPath -Destination (Join-Path $dest 'SDVGlauncher.ico')
& $csc /nologo /target:winexe "/out:$app\pearl-bridge-visual.exe" (Join-Path $root 'desktop\pearl-bridge-visual.cs')
if ($LASTEXITCODE -ne 0) { throw 'Windows helper build failed.' }
if ($ArtifactDirectory) {
    if (-not $env:GITHUB_OUTPUT) { throw 'ArtifactDirectory is only for GitHub Actions.' }
    "artifact_root=$scratch" | Out-File -FilePath $env:GITHUB_OUTPUT -Encoding utf8 -Append
} else {
    Compress-Archive -LiteralPath $dest -DestinationPath (Join-Path $out 'SDVGlauncher-win-x64.zip') -Force
    Write-Output "Ready: $out\SDVGlauncher-win-x64.zip"
}
