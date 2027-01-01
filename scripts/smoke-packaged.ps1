[CmdletBinding()]
param([Parameter(Mandatory)][string]$LauncherDirectory)
$ErrorActionPreference = 'Stop'
if ($env:CI -ne 'true') { throw 'Packaged smoke test is for the disposable CI runner only.' }
$app = (Resolve-Path -LiteralPath $LauncherDirectory).Path
$scratch = Join-Path $env:RUNNER_TEMP ("sdvg-smoke-" + [guid]::NewGuid().ToString('N'))
New-Item $scratch -ItemType Directory | Out-Null
$env:SDVG_CI_PROFILE = $scratch
$env:SDVG_CI_SMOKE_RESULT = Join-Path $scratch 'result.txt'
$exe = Join-Path $app 'SDVG.exe'
$root = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'SDVGLauncher'
$instances = Join-Path $root 'instances.json'
if (Test-Path -LiteralPath $instances) { throw 'Expected a disposable runner without existing launcher profiles.' }
$fixture = Join-Path $scratch 'fixture-game'
$mods = Join-Path $fixture 'mods'
New-Item -ItemType Directory -Force $mods,$root | Out-Null
New-Item -ItemType File (Join-Path $mods 'active.jar'),(Join-Path $mods 'inactive.jar.disabled'),(Join-Path $mods 'notes.txt') | Out-Null
$data = @(@{ Name = 'Passport CI'; Version = '1.21.1'; Loader = 'Fabric'; GameDir = $fixture; Nick = 'private-ci-value' })
ConvertTo-Json -InputObject $data | Set-Content -LiteralPath $instances -Encoding utf8NoBOM
try {
$child = Start-Process -FilePath $exe -ArgumentList '--sdvg-ci-smoke' -WindowStyle Hidden -WorkingDirectory $app -PassThru
if (-not $child.WaitForExit(55000)) {
  Stop-Process -Id $child.Id
  throw 'Packaged launcher did not finish its startup smoke test.'
}
$child.Refresh()
$result = Get-Content -LiteralPath $env:SDVG_CI_SMOKE_RESULT -ErrorAction SilentlyContinue
if ($child.ExitCode -ne 0 -or $result -ne 'PASS startup, backend state, theme toggle, zoom controls') {
  throw "Packaged launcher failed (exit $($child.ExitCode)): $result"
}
$file = Join-Path $scratch 'ui-zoom.json'
if (!(Test-Path -LiteralPath $file) -or (Get-Content -Raw -LiteralPath $file | ConvertFrom-Json) -ne 1) {
  throw 'Scale control did not save its reset state.'
}
Write-Output $result
} finally { Remove-Item -LiteralPath $instances -ErrorAction SilentlyContinue }
