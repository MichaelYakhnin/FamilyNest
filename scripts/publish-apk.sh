#!/usr/bin/env bash
# Copies the release APK to the server's download page (/download/).
# Usage: scripts/publish-apk.sh [path/to/app.apk] [ssh-host]
set -euo pipefail
cd "$(dirname "$0")/.."

apk="${1:-mobile/android/app/build/outputs/apk/release/app-release.apk}"
host="${2:-mini-pc}"

[ -f "$apk" ] || { echo "No APK at $apk (build it with ./gradlew assembleRelease)" >&2; exit 1; }

# Upload under a temporary name, then rename: a download in progress never
# gets a half-copied file.
ssh "$host" 'mkdir -p ~/FamilyNest/downloads'
scp "$apk" "$host:FamilyNest/downloads/.familynest.apk.part"
ssh "$host" 'mv ~/FamilyNest/downloads/.familynest.apk.part ~/FamilyNest/downloads/familynest.apk'
echo "Published $(du -h "$apk" | cut -f1) APK to $host"
