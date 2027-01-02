#!/usr/bin/env bash
set -euo pipefail
[ "${CI:-}" = true ] || { printf '%s\n' 'Smoke test is for a disposable CI runner.' >&2; exit 1; }
package="$1"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT
export SDVG_CI_PROFILE="$scratch/electron-profile"
export SDVG_CI_SMOKE_RESULT="$scratch/result.txt"
mkdir -p "$SDVG_CI_PROFILE" "$scratch/extracted"
case "$package" in
  *.zip)
    ditto -x -k "$package" "$scratch/extracted"
    exe="$scratch/extracted/SDVGlauncher.app/Contents/MacOS/Electron"
    codesign --verify --deep --strict "$scratch/extracted/SDVGlauncher.app"
    expected_arch="$(uname -m)"
    file "$exe" | grep -F "$expected_arch"
    config="$HOME/Library/Application Support"
    ;;
  *.tar.gz)
    tar -xzf "$package" -C "$scratch/extracted"
    exe="$scratch/extracted/SDVGlauncher/SDVGlauncher"
    file "$scratch/extracted/SDVGlauncher/runtime/electron" | grep -F 'x86-64'
    export XDG_CONFIG_HOME="$scratch/xdg-config"
    config="$XDG_CONFIG_HOME"
    ;;
  *) printf '%s\n' "Unrecognized bundle type" >&2; exit 1;;
esac
instances="$config/SDVGLauncher/instances.json"
[ ! -e "$instances" ] || { printf 'Refusing to replace existing test profiles.\n' >&2; exit 1; }
mkdir -p "$(dirname "$instances")" "$scratch/fixture-game/mods"
trap 'rm -f "$instances"; rm -rf "$scratch"' EXIT
touch "$scratch/fixture-game/mods/"{active.jar,inactive.jar.disabled,notes.txt}
python3 - "$instances" "$scratch/fixture-game" <<'PY'
import json, subprocess, sys
from pathlib import Path
file, game = sys.argv[1:]
Path(file).write_text(json.dumps([{'Name':'Passport CI','Version':'1.21.1','Loader':'Fabric','GameDir':game,'Nick':'private-ci-value'}]), encoding='utf-8')
PY
python3 - "$exe" <<'PY'
import json, os, signal, subprocess, sys
from pathlib import Path
cmd = [sys.argv[1], '--sdvg-ci-smoke']
if sys.platform.startswith('linux'):
    cmd = ['xvfb-run', '-a', '-s', '-screen 0 1600x1000x24', *cmd]
proc = subprocess.Popen(cmd, start_new_session=True)
try:
    code = proc.wait(timeout=90)
except subprocess.TimeoutExpired:
    os.killpg(proc.pid, signal.SIGKILL)
    proc.wait()
    raise RuntimeError('Packaged app failed to finish within 90 seconds')
report = Path(os.environ['SDVG_CI_SMOKE_RESULT'])
result = report.read_text().strip() if report.exists() else ''
assert code == 0 and result == 'PASS startup, backend state, theme toggle, zoom controls', (code, result)
zoom = Path(os.environ['SDVG_CI_PROFILE']) / 'ui-zoom.json'
assert json.loads(zoom.read_text()) == 1
print('PASS: native package boot + live backend + shared UI workflows')
PY
