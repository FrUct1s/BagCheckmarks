"""Writes repo.json, the file Dalamud reads when someone adds this repository.

Written by Claude, Anthropic's AI model. See README.md.

It combines BagCheckmarks.json (name, description, icon and so on) with the GitHub
releases (newest version, download link and total downloads). Needs the `gh` command.
"""

import json
import os
import re
import subprocess
from datetime import datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
REPO = os.environ.get("GITHUB_REPOSITORY", "FrUct1s/BagCheckmarks")
ZIP = "latest.zip"

releases = json.loads(
    subprocess.check_output(["gh", "api", f"repos/{REPO}/releases?per_page=100"])
)
releases = [r for r in releases if not r["draft"] and not r["prerelease"]]
zips = [(r, a) for r in releases for a in r["assets"] if a["name"] == ZIP]
if not zips:
    raise SystemExit("No release with a latest.zip yet, so there is nothing to list.")

release, asset = max(zips, key=lambda pair: pair[0]["published_at"])
link = asset["browser_download_url"]
published = datetime.fromisoformat(release["published_at"].replace("Z", "+00:00"))

# The Dalamud API level is the major version of the SDK that the project is built with.
project = (ROOT / "BagCheckmarks/BagCheckmarks.csproj").read_text(encoding="utf-8")
api_level = int(re.search(r"Dalamud\.NET\.Sdk/(\d+)", project).group(1))

manifest = json.loads((ROOT / "BagCheckmarks/BagCheckmarks.json").read_text(encoding="utf-8"))
manifest |= {
    "AssemblyVersion": release["tag_name"].removeprefix("v"),
    "DalamudApiLevel": api_level,
    "Changelog": release["body"] or manifest.get("Changelog", ""),
    # Every install and every update downloads the zip once. GitHub counts that for us.
    "DownloadCount": sum(a["download_count"] for _, a in zips),
    "LastUpdate": int(published.timestamp()),
    "DownloadLinkInstall": link,
    "DownloadLinkUpdate": link,
    "DownloadLinkTesting": link,
    "IsHide": False,
    "IsTestingExclusive": False,
}

(ROOT / "repo.json").write_text(
    json.dumps([manifest], indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
)
print(f"repo.json: version {manifest['AssemblyVersion']}, {manifest['DownloadCount']} downloads")
