#!/usr/bin/env bash
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "$0")" && pwd)"
CLIENT_ROOT="$(cd "$PROJECT_ROOT/../Software_client" && pwd)"

LINK_SCRIPTS="$PROJECT_ROOT/Assets/_LinkScripts"
LINK_AUTOMATION="$PROJECT_ROOT/Assets/_LinkAutomation"

mkdir -p "$PROJECT_ROOT/Assets"
rm -rf "$LINK_SCRIPTS" "$LINK_AUTOMATION"
ln -s "$CLIENT_ROOT/Assets/Scripts" "$LINK_SCRIPTS"
ln -s "$CLIENT_ROOT/Assets/Automation" "$LINK_AUTOMATION"

echo "Linked:"
echo "  $LINK_SCRIPTS -> $CLIENT_ROOT/Assets/Scripts"
echo "  $LINK_AUTOMATION -> $CLIENT_ROOT/Assets/Automation"
