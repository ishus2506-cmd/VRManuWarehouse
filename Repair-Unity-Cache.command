#!/bin/bash
set -euo pipefail

PROJECT_DIR="$(cd "$(dirname "$0")" && pwd)"

if [[ ! -d "$PROJECT_DIR/Assets" || ! -d "$PROJECT_DIR/Packages" || ! -d "$PROJECT_DIR/ProjectSettings" ]]; then
  echo "ERROR: Run this from the VRManuWarehouse project folder."
  exit 1
fi

if pgrep -f '[U]nity.app/Contents/MacOS/Unity' >/dev/null 2>&1; then
  echo "Close Unity Editor completely, then double-click this file again."
  exit 1
fi

if [[ -d "$PROJECT_DIR/Library" ]]; then
  BACKUP="$PROJECT_DIR/Library_corrupt_backup_$(date +%Y%m%d_%H%M%S)"
  mv "$PROJECT_DIR/Library" "$BACKUP"
  echo "Moved the generated Unity cache to:"
  echo "$BACKUP"
else
  echo "No Library cache exists; Unity will create a fresh one."
fi

echo
echo "Project assets, scenes, scripts, Packages/manifest.json and ProjectSettings were not deleted."
echo "Open this project again in Unity Hub using Editor 6000.6.5f1."
echo "Unity will rebuild Library and reimport assets. Keep the computer awake until import finishes."
