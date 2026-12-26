#!/usr/bin/env bash
# Compares the public API with Microsoft's Windows.UI.Text.Core and fails when less of it matches than before.
#   api-compat/check.sh [folder of the vseditor-apigap checkout]
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/.." && pwd)"
tool="${1:-${APIGAP:-$HOME/wpf-tools/vseditor-apigap}}"
floor="$(cat "$here/floor.txt")"

dotnet build "$root/src/LeXtudio.UI.Text.Core" -c Release -p:TextCoreDesktopOnly=true -v q -nologo
dotnet run --project "$tool/VSEditorApiGap.csproj" -c Release -- \
  --config "$here/gap.json" --out "$root/artifacts/api-compat" --min-score "$floor"
