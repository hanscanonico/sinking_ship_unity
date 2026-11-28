#!/usr/bin/env python3
"""Fetch what tools/figures/person.py builds the person from, and check what is committed.

Everything here is CC0 but MPFB's own code, which is a tool and no part of the game
(Assets/Art/SOURCES.md has each licence as it was read):

  MPFB 2.0.18            MakeHuman Plugin For Blender, the add-on (GPL-3.0-or-later code; its
                         base mesh, targets, rigs and weights are MakeHuman's, CC0)
  makehuman_system_assets  MakeHuman's own skins, eyes, hair, clothes and shoes, CC0

Both are downloaded once into CACHE (default: a folder in the system's temp directory) from
the pinned addresses below and held to their SHA-256. Then, by hand, once a machine:

  1. In Blender 4.5: Edit, Preferences, Get Extensions, Install from Disk, the MPFB zip
     (or bpy.ops.extensions.package_install_files(filepath=ZIP, repo="user_default",
     enable_on_install=True)).
  2. Unzip the pack into MPFB's user data folder — this script does it with --into FOLDER;
     on Windows FOLDER is
     %APPDATA%/Blender Foundation/Blender/4.5/extensions/.user/user_default/mpfb/data
     (LocationService.get_user_data() says it on any machine).
  3. In Blender: REPO = "…"; exec(open(REPO + "/tools/figures/person.py").read()); build()
     and then FIGURE = "person"; exec(open(REPO + "/tools/export_figure.py").read()).

The animation library (Quaternius, Universal Animation Library, Standard, v3.0 of
2026-06-16, CC0) is committed as it came, Assets/Art/Figures/moves/UAL1_Standard.fbx:
its download at quaternius.itch.io is a form and no address to pin. This script only holds
that file to its SHA-256.

The requests carry a generic User-Agent and nothing of this project.
"""

import argparse
import hashlib
import os
import sys
import tempfile
import urllib.request
import zipfile

AGENT = "figure-fetch/1.0"

FETCHED = {
    "mpfb-2.0.18.zip": (
        "https://extensions.blender.org/download/sha256:c075b3e9b94b8e5556a5f03f4653602d02ea306de08126e8f55ed6dee28a2dad/add-on-mpfb-v2.0.18.zip",
        "c075b3e9b94b8e5556a5f03f4653602d02ea306de08126e8f55ed6dee28a2dad",
    ),
    "makehuman_system_assets_cc0.zip": (
        "https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip",
        "b542127a8e25547c7c29c19f2d1d2adb9a664c80396ecd694095dbc8028a0107",
    ),
}

COMMITTED = {
    "Assets/Art/Figures/moves/UAL1_Standard.fbx": "21b32d912da3cb93426d974fb945e86f5b2e86970acd2ce89905e0fbf9f1dcc2",
}


def digest(path):
    hashed = hashlib.sha256()
    with open(path, "rb") as file:
        for block in iter(lambda: file.read(1 << 20), b""):
            hashed.update(block)
    return hashed.hexdigest()


def fetch(cache, name):
    url, wanted = FETCHED[name]
    path = os.path.join(cache, name)
    if not os.path.exists(path):
        request = urllib.request.Request(url, headers={"User-Agent": AGENT})
        with urllib.request.urlopen(request) as answer, open(path + ".part", "wb") as out:
            for block in iter(lambda: answer.read(1 << 20), b""):
                out.write(block)
        os.replace(path + ".part", path)
        print("fetched", url)
    found = digest(path)
    if found != wanted:
        raise SystemExit("figures: %s is %s, not the %s it was when it was read" % (name, found, wanted))
    return path


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--cache", default=os.path.join(tempfile.gettempdir(), "sinking_ship_figures"))
    parser.add_argument("--into", help="MPFB's user data folder: the pack is unzipped into it")
    args = parser.parse_args()
    os.makedirs(args.cache, exist_ok=True)
    repo = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
    for path, wanted in COMMITTED.items():
        found = digest(os.path.join(repo, path))
        if found != wanted:
            raise SystemExit("figures: %s is %s, not %s (git lfs pull?)" % (path, found, wanted))
        print("held", path)
    paths = {name: fetch(args.cache, name) for name in FETCHED}
    for name, path in paths.items():
        print("held", path)
    if args.into:
        with zipfile.ZipFile(paths["makehuman_system_assets_cc0.zip"]) as pack:
            pack.extractall(args.into)
        print("unzipped the pack into", args.into)
    print("figures: PASS")


if __name__ == "__main__":
    sys.exit(main())
