"""Writes repo.json for people who added this repository's own address to Dalamud.

AI declaration: Copilot. Claude (Anthropic) writes, FrUct1s plans, reviews and tests. See README.md.

Run it before a version is pushed to the main branch, and commit repo.json with it: it lists
the version in BagCheckmarks.csproj as the release. The usual address, with testing versions
and current download counts, is https://fruct1s.github.io/Plugins/repo.json.
Needs the `gh` command.
"""

import json
import re
import subprocess
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
REPO = "FrUct1s/BagCheckmarks"

project = (ROOT / "BagCheckmarks/BagCheckmarks.csproj").read_text(encoding="utf-8")
version = re.search(r"<Version>(.*)</Version>", project).group(1)
link = f"https://github.com/{REPO}/releases/download/v{version}/latest.zip"
releases = json.loads(
    subprocess.check_output(["gh", "api", f"repos/{REPO}/releases?per_page=100"], text=True, encoding="utf-8")
)

manifest = json.loads((ROOT / "BagCheckmarks/BagCheckmarks.json").read_text(encoding="utf-8"))
manifest |= {
    "AssemblyVersion": version,
    # The Dalamud API level is the major version of the SDK that the project is built with.
    "DalamudApiLevel": int(re.search(r"Dalamud\.NET\.Sdk/(\d+)", project).group(1)),
    "DownloadCount": sum(
        a["download_count"] for r in releases for a in r["assets"] if a["name"] == "latest.zip"
    ),
    "LastUpdate": int(time.time()),
    "DownloadLinkInstall": link,
    "DownloadLinkUpdate": link,
    "DownloadLinkTesting": link,
    "IsHide": False,
    "IsTestingExclusive": False,
}

(ROOT / "repo.json").write_text(
    json.dumps([manifest], indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
)
print(f"repo.json: {version}, {manifest['DownloadCount']} downloads")
