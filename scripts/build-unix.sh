#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "$0")/.." && pwd)"
name=SDVGlauncher
version=45.8.3
out="$ROOT/out/unix"
mkdir -p "$out"
staging="$(mktemp -d "$out/tmp.XXXXXX")"
trap 'rm -rf "$staging"' EXIT
case "$(uname -s)/$(uname -m)" in
  Linux/x86_64)  platform=linux; arch=x64; rid=linux-x64;;
  Darwin/arm64)  platform=darwin; arch=arm64; rid=osx-arm64;;
  Darwin/x86_64) platform=darwin; arch=x64; rid=osx-x64;;
  *) printf 'No package target for %s/%s\n' "$(uname -s)" "$(uname -m)" >&2; exit 1;;
esac
suffix=
if [[ "${SDVG_MAC_TARGET:-}" == arm64-compile-only && "$platform/$arch" == darwin/x64 ]]; then
  arch=arm64; rid=osx-arm64; suffix=-compile-only
elif [[ -n "${SDVG_MAC_TARGET:-}" ]]; then
  printf '%s\n' 'Cross-packaging supports only Apple Silicon from an Intel Mac.' >&2
  exit 1
fi
archive="electron-v$version-$platform-$arch.zip"
base="https://github.com/electron/electron/releases/download/v$version"
download() { curl --proto '=https' --tlsv1.2 --fail --show-error --silent --location --retry 3 --max-time 150 "$1" -o "$2"; }
download "$base/SHASUMS256.txt" "$staging/SHASUMS256.txt"
download "$base/$archive" "$staging/$archive"
(cd "$staging"; awk -v name="$archive" '$2==name || $2==("*" name) {print $1 "  " name; ok++} END {if(ok!=1)exit 1}' SHASUMS256.txt > verify.txt; shasum -a 256 -c verify.txt)
if [[ "$platform" == darwin ]]; then
  ditto -x -k "$staging/$archive" "$staging/runtime"
  app="$staging/$name.app"
  mv "$staging/runtime/Electron.app" "$app"
  resources="$app/Contents/Resources"
  /usr/libexec/PlistBuddy -c "Set :CFBundleDisplayName $name" "$app/Contents/Info.plist" ||
    /usr/libexec/PlistBuddy -c "Add :CFBundleDisplayName string $name" "$app/Contents/Info.plist"
  /usr/libexec/PlistBuddy -c "Set :CFBundleName $name" "$app/Contents/Info.plist"
  /usr/libexec/PlistBuddy -c 'Set :CFBundleIdentifier io.sdvg.launcher' "$app/Contents/Info.plist"
  bundle="$out/$name-macos-$arch$suffix.zip"
else
  app="$staging/$name"
  mkdir -p "$app/runtime"
  unzip -q "$staging/$archive" -d "$app/runtime"
  resources="$app/runtime/resources"
  cat > "$app/$name" <<'START'
#!/usr/bin/env bash
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
exec "$here/runtime/electron" "$@"
START
  chmod 755 "$app/$name"
  bundle="$out/$name-linux-$arch.tar.gz"
fi
mkdir -p "$resources/app"
find "$ROOT/desktop" -maxdepth 1 -type f ! -name '*.cs' -exec cp {} "$resources/app/" \;
cp "$ROOT/THIRD-PARTY-NOTICES.txt" "$resources/app/THIRD-PARTY-NOTICES.txt"
dotnet publish "$ROOT/SDVGLauncher/SDVGLauncher.csproj" -c Release -m:1 -r "$rid" --self-contained true -o "$resources/app/backend"
test -x "$resources/app/backend/SDVGLauncher"
if [[ "$platform" == darwin ]]; then
  # Ad-hoc integrity signing only; this is not a Developer ID or notarization.
  codesign --force --deep --sign - --timestamp=none "$app"
  codesign --verify --deep --strict "$app"
  ditto -c -k --keepParent "$app" "$bundle"
else
  tar -C "$staging" -czf "$bundle" "$name"
fi
(cd "$out"; shasum -a 256 "$(basename "$bundle")" > "$(basename "$bundle").sha256")
printf 'Ready: %s\n' "$bundle"
if [[ -n "${GITHUB_OUTPUT:-}" ]]; then
  printf 'bundle=%s\n' "$bundle" >> "$GITHUB_OUTPUT"
fi
