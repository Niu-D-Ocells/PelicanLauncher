#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(dotnet msbuild src/PelicanLauncher.App -getProperty:Version)
dotnet test -c Release
mkdir -p publish
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
for rid in linux-x64 win-x64; do
  dir="$out/$rid/PelicanLauncher"
  dotnet publish src/PelicanLauncher.App -c Release -r "$rid" --self-contained true -p:DebugType=None -o "$dir"
  cp README.md README.es.md RELEASE_NOTES.md "$dir/"
  cp src/PelicanLauncher.App/Assets/Fonts/OFL.txt "$dir/PixelifySans-OFL.txt"
  name="PelicanLauncher.$version.$rid"
  if [[ $rid == win-x64 ]]; then
    (cd "$out/$rid" && zip -qr "$out/$name.zip" PelicanLauncher)
  else
    tar -C "$out/$rid" -czf "$out/$name.tar.gz" PelicanLauncher
  fi
done
(cd "$out" && sha256sum *.zip *.tar.gz >SHA256SUMS)
cp "$out"/{*.zip,*.tar.gz,SHA256SUMS} publish/
