#!/usr/bin/env bash
set -euo pipefail
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
editor_version="$(sed -n 's/^m_EditorVersion: //p' "$project_dir/ProjectSettings/ProjectVersion.txt")"
editor_version="${editor_version%$'\r'}"
editor_path="${UNITY_EDITOR:-$HOME/Unity/Hub/Editor/$editor_version/Editor/Unity}"
if [[ -z "${UNITY_EDITOR:-}" && ! -x "$editor_path" ]]; then
  for candidate in "/opt/unityhub/editor/$editor_version/Editor/Unity" "/opt/Unity/Editor/Unity"; do
    if [[ -x "$candidate" ]]; then editor_path="$candidate"; break; fi
  done
fi
mkdir -p "$project_dir/Builds"
build_log="$project_dir/Builds/phase02j-build.log"
if [[ ! -x "$editor_path" ]]; then
  printf 'Unity Editor not found or not executable: %s\nSet UNITY_EDITOR to the installed Unity executable.\n' "$editor_path" >&2
  exit 1
fi
if "$editor_path" -batchmode -nographics -quit -projectPath "$project_dir" \
  -buildTarget Linux64 -executeMethod VisionStarchasers.Editor.ReviewBuild.BuildLinux \
  -logFile "$build_log"; then
  python3 "$project_dir/Tools/check_build_log.py" "$build_log"
  player_path="$project_dir/Builds/Phase02J-Linux/void-eternity.x86_64"
  if [[ ! -f "$player_path" || ! -f "$project_dir/Builds/Phase02J-Linux/UnityPlayer.so" || ! -d "$project_dir/Builds/Phase02J-Linux/void-eternity_Data" ]]; then
    printf 'Unity exited successfully, but the player files are incomplete. Log: %s\n' "$build_log" >&2
    exit 1
  fi
  chmod +x "$player_path"
  printf 'Build finished: %s\nRun: "%s"\n' "$player_path" "$player_path"
else
  build_status=$?
  printf 'Build failed (exit %s). Log: %s\n' "$build_status" "$build_log" >&2
  if [[ "$build_status" -eq 199 ]]; then
    printf 'Unity startup stopped before the build initialized. Run this script in your normal desktop terminal.\nThe batch build does not open the Editor UI.\n' >&2
  fi
  exit "$build_status"
fi
