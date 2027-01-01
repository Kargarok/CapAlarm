#!/bin/sh
# Builds a plugin and updates what Dalamud downloads: dist/<plugin>-<version>.zip and repo.json.
# Before running: raise <Version> in <plugin>/<plugin>.csproj, or Dalamud will see no update.
# Usage: DALAMUD_HOME=<folder with Dalamud files> ./publish.sh CapAlarm
set -eu
cd "$(dirname "$0")"
plugin=${1:?usage: ./publish.sh <plugin>}
dotnet build "$plugin" -c Release
python3 -I - "$plugin" <<'PY'
import json, pathlib, shutil, sys, time

plugin = sys.argv[1]
out = pathlib.Path(plugin, "bin", "Release", plugin)
manifest = json.loads((out / f"{plugin}.json").read_text(encoding="utf-8-sig"))
zip_path = pathlib.Path("dist", f"{plugin}-{manifest['AssemblyVersion']}.zip")
if zip_path.exists():
    sys.exit(f"{zip_path} is already published. Raise <Version> in {plugin}.csproj first.")
zip_path.parent.mkdir(exist_ok=True)
shutil.copyfile(out / "latest.zip", zip_path)

# The file name holds the version, so a cached older zip is never served as the new one.
url = f"https://raw.githubusercontent.com/Kargarok/FFXIV-Plugins/main/{zip_path.as_posix()}"
manifest |= {
    "LastUpdate": int(time.time()),
    "DownloadLinkInstall": url,
    "DownloadLinkUpdate": url,
    "DownloadLinkTesting": url,
}
repo_path = pathlib.Path("repo.json")
entries = json.loads(repo_path.read_text()) if repo_path.exists() else []
entries = [e for e in entries if e["InternalName"] != plugin] + [manifest]
repo_path.write_text(json.dumps(entries, indent=2) + "\n")
print("Published", zip_path)
PY
