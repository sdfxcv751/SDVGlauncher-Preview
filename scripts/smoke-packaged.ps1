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
