"""Writes repo.json, the file Dalamud reads to offer this plugin in its installer.

Written by Claude, Anthropic's AI model. See README.md.

It combines BagCheckmarks.json (name, description, icon and so on) with the GitHub
releases: the newest release for everyone, and the newest pre-release for people who
chose testing versions in the installer. Needs the `gh` command.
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


def github(path, *options):
    return subprocess.check_output(["gh", "api", f"repos/{REPO}/{path}", *options], text=True)


def version(release):
    return tuple(int(n) for n in release["tag_name"].removeprefix("v").split("."))


def link(release):
    return next(a["browser_download_url"] for a in release["assets"] if a["name"] == ZIP)


def api_level(release):
    """The Dalamud API level is the major version of the SDK that the project is built with."""
    project = github(
        f"contents/BagCheckmarks/BagCheckmarks.csproj?ref={release['tag_name']}",
        "-H", "Accept: application/vnd.github.raw",
    )
    return int(re.search(r"Dalamud\.NET\.Sdk/(\d+)", project).group(1))


releases = [
    r for r in json.loads(github("releases?per_page=100"))
    if not r["draft"] and any(a["name"] == ZIP for a in r["assets"])
]
stable = max((r for r in releases if not r["prerelease"]), key=version, default=None)
if stable is None:
    raise SystemExit("No release with a latest.zip yet, so there is nothing to list.")

# A pre-release is only a testing version as long as it is newer than the release.
testing = max(releases, key=version)
if not testing["prerelease"]:
    testing = None

manifest = json.loads((ROOT / "BagCheckmarks/BagCheckmarks.json").read_text(encoding="utf-8"))
published = datetime.fromisoformat(stable["published_at"].replace("Z", "+00:00"))
manifest |= {
    "AssemblyVersion": stable["tag_name"].removeprefix("v"),
    "DalamudApiLevel": api_level(stable),
    "Changelog": stable["body"] or "",
    # Every install and every update downloads the zip once. GitHub counts that for us.
    "DownloadCount": sum(
        a["download_count"] for r in releases for a in r["assets"] if a["name"] == ZIP
    ),
    "LastUpdate": int(published.timestamp()),
    "DownloadLinkInstall": link(stable),
    "DownloadLinkUpdate": link(stable),
    "DownloadLinkTesting": link(testing or stable),
    "IsHide": False,
    "IsTestingExclusive": False,
}
if testing:
    manifest |= {
        "TestingAssemblyVersion": testing["tag_name"].removeprefix("v"),
        "TestingDalamudApiLevel": api_level(testing),
        "TestingChangelog": testing["body"] or "",
    }

(ROOT / "repo.json").write_text(
    json.dumps([manifest], indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
)
print(
    f"repo.json: release {stable['tag_name']},",
    f"testing {testing['tag_name'] if testing else 'none'},",
    f"{manifest['DownloadCount']} downloads",
)
