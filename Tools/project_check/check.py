#!/usr/bin/env python3
"""Fails when a fresh clone would not open as the same Unity project: missing settings, .meta files or packages."""
import json
import os
import re
import subprocess
import sys

REQUIRED = [
    "Packages/manifest.json",
    "Packages/packages-lock.json",
    "ProjectSettings/ProjectVersion.txt",
    "ProjectSettings/ProjectSettings.asset",
    "ProjectSettings/GraphicsSettings.asset",
    "ProjectSettings/QualitySettings.asset",
    "ProjectSettings/EditorBuildSettings.asset",
]


def hidden(path):
    """Unity skips names starting with a dot or ending in ~, and gives them no .meta file."""
    return any(p.startswith(".") or p.endswith("~") for p in path.split("/"))


def main():
    root = subprocess.run(["git", "rev-parse", "--show-toplevel"], check=True, capture_output=True, text=True).stdout.strip()
    os.chdir(root)
    files = subprocess.run(["git", "ls-files", "-z"], check=True, capture_output=True, text=True).stdout.split("\0")
    files = {f for f in files if f}
    problems = [f"missing: {f}" for f in REQUIRED if f not in files]

    assets = {f for f in files if f.startswith("Assets/") and not hidden(f)}
    metas = {f for f in assets if f.endswith(".meta")}
    things = assets - metas
    folders = set()
    for f in files:
        if f.startswith("Assets/"):
            d = os.path.dirname(f)
            while d != "Assets":
                if not hidden(d):
                    folders.add(d)
                d = os.path.dirname(d)
    problems += [f"no .meta file: {f}" for f in sorted((things | folders)) if f + ".meta" not in metas]
    problems += [f".meta file for nothing: {m}" for m in sorted(metas) if m[:-5] not in things and m[:-5] not in folders]

    owner, guids = {}, set()
    for m in sorted(metas):
        with open(m, encoding="utf-8") as f:
            found = re.search(r"^guid: ([0-9a-f]{32})\s*$", f.read(), re.M)
        if not found:
            problems.append(f"no guid: {m}")
        elif found[1] in owner:
            problems.append(f"same guid: {owner[found[1]]} and {m}")
        else:
            owner[found[1]] = m
            guids.add(found[1])

    if "ProjectSettings/EditorBuildSettings.asset" in files:
        with open("ProjectSettings/EditorBuildSettings.asset", encoding="utf-8") as f:
            text = f.read()
        for path, guid in re.findall(r"path: (Assets/\S+)\s+guid: ([0-9a-f]{32})", text):
            if path not in files:
                problems.append(f"scene in the build list is missing: {path}")
            elif owner.get(guid) != path + ".meta":
                problems.append(f"scene in the build list has another guid: {path}")

    if "Packages/packages-lock.json" in files and "Packages/manifest.json" in files:
        with open("Packages/manifest.json", encoding="utf-8") as f:
            wanted = json.load(f)["dependencies"]
        with open("Packages/packages-lock.json", encoding="utf-8") as f:
            locked = json.load(f)["dependencies"]
        for name, version in sorted(wanted.items()):
            if name not in locked:
                problems.append(f"package not in packages-lock.json: {name}")
            elif locked[name].get("depth") == 0 and locked[name]["version"] != version:
                problems.append(f"package version differs: {name} {version}, locked {locked[name]['version']}")

    for p in problems:
        print(p)
    print(f"{len(things)} assets, {len(metas)} .meta files, {len(problems)} problem(s)")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
