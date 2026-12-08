#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT="$ROOT/artifacts"
PUBLISH="$OUT/linux-x64"

rm -rf "$PUBLISH"
dotnet publish "$ROOT/src/PrototypeStudio.App/PrototypeStudio.App.csproj" \
  -c Release \
  -r linux-x64 \
  --self-contained false \
  -o "$PUBLISH"

tar -C "$OUT" -czf "$OUT/PrototypeStudio-linux-x64.tar.gz" linux-x64
echo "Wrote $OUT/PrototypeStudio-linux-x64.tar.gz"
