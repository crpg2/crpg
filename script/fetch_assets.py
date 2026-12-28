"""Completes the cRPG folder of the game client or server with the assets of the last patch.

Only what is missing is downloaded: the files already in the folder are the ones of the next patch. The maps of the client
are copied to the server, so a new or changed map only has to be in the client.

  python fetch_assets.py client "<Bannerlord folder>"
  python fetch_assets.py server "<dedicated server folder>" --client "<Bannerlord folder>"

The folder is MB_CLIENT_PATH or MB_SERVER_PATH by default.
"""

import argparse
import filecmp
import io
import os
import shutil
import sys
import tarfile
import tempfile
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
import zipfile
from concurrent.futures import ThreadPoolExecutor


# Committed with the version that removes them, so that beta, production and every PC agree.
REMOVED_ASSETS_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "data", "removed-assets.txt")


class RemoteFile(io.RawIOBase):
    """Reads parts of a remote file, to extract a few files of a zip without downloading all of it."""

    def __init__(self, url):
        self.url = url
        self.position = 0
        with urllib.request.urlopen(urllib.request.Request(url, method="HEAD"), timeout=60) as res:
            self.size = int(res.headers["Content-Length"])

    def readable(self):
        return True

    def seekable(self):
        return True

    def tell(self):
        return self.position

    def seek(self, offset, whence=io.SEEK_SET):
        self.position = offset + {io.SEEK_SET: 0, io.SEEK_CUR: self.position, io.SEEK_END: self.size}[whence]
        return self.position

    def readinto(self, buffer):
        end = min(self.position + len(buffer), self.size)
        if end <= self.position:
            return 0
        req = urllib.request.Request(self.url, headers={"Range": f"bytes={self.position}-{end - 1}"})
        with urllib.request.urlopen(req, timeout=60) as res:
            if res.status != 206:
                raise OSError(f"{self.url} can't be read partially")
            data = res.read()
        buffer[: len(data)] = data
        self.position += len(data)
        return len(data)


def read_removed_names():
    with open(REMOVED_ASSETS_PATH, encoding="utf-8-sig") as file:
        lines = (line.strip() for line in file)
        return {line for line in lines if line and not line.startswith("#")}


def local_names(folder):
    return set(os.listdir(folder)) if os.path.isdir(folder) else set()


def missing_names(module, folder, live, removed):
    local = local_names(os.path.join(module, folder))
    if local & removed:
        sys.exit(f"In data/removed-assets.txt but still in {folder}: {', '.join(sorted(local & removed))}")
    return sorted(live - local - removed)


def install(source, module, folder, name):
    os.makedirs(os.path.join(module, folder), exist_ok=True)
    os.replace(source, os.path.join(module, folder, name))
    print(f"fetched {os.path.join(folder, name)}", flush=True)


def fetch_tar(url, member, module, folder, temp):
    with tempfile.TemporaryDirectory(dir=temp) as target:
        # The website answers with its home page when a file doesn't exist, which fails here.
        with urllib.request.urlopen(url, timeout=60) as res, tarfile.open(fileobj=res, mode="r|gz") as tar:
            tar.extractall(target, (m for m in tar if m.name.split("/")[0] == member), filter="data")
        install(os.path.join(target, member), module, folder, member)


def fetch_client(module, url, removed, temp):
    with urllib.request.urlopen(f"{url}/hash.xml", timeout=60) as res:
        root = ET.fromstring(res.read())
    jobs = []
    for tag, folder in (("Asset", "AssetPackages"), ("Map", "SceneObj")):
        live = {node.get("Name") for node in root.iter(tag)}
        if not live:
            sys.exit(f"{url}/hash.xml has no {tag}")
        for name in missing_names(module, folder, live, removed):
            jobs.append((f"{url}/{folder}/{urllib.parse.quote(name)}.tar.gz", name, module, folder, temp))
    if "ModuleSounds" not in local_names(module):
        jobs.append((f"{url}/rest.tar.gz", "ModuleSounds", module, "", temp))
    with ThreadPoolExecutor(4) as pool:
        list(pool.map(lambda job: fetch_tar(*job), jobs))


def map_files(folder):
    return {
        os.path.relpath(os.path.join(root, name), folder) for root, _, names in os.walk(folder) for name in names
    }


def is_same_map(first, second):
    files = map_files(first)
    return files == map_files(second) and all(
        filecmp.cmp(os.path.join(first, name), os.path.join(second, name)) for name in files
    )


def copy_client_maps(module, client_module, removed, temp):
    source = os.path.join(client_module, "SceneObj")
    target = os.path.join(module, "SceneObj")
    names = sorted(local_names(source) - removed)
    with ThreadPoolExecutor(4) as pool:
        same = pool.map(lambda name: is_same_map(os.path.join(source, name), os.path.join(target, name)), names)
        changed = [name for name, is_same in zip(names, same) if not is_same]
    for name in changed:
        copy = os.path.join(temp, "client", name)
        shutil.copytree(os.path.join(source, name), copy)
        if os.path.isdir(os.path.join(target, name)):
            os.makedirs(os.path.join(temp, "replaced"), exist_ok=True)
            os.replace(os.path.join(target, name), os.path.join(temp, "replaced", name))
        install(copy, module, "SceneObj", name)


def fetch_server(module, url, removed, temp, client_module):
    if client_module:
        copy_client_maps(module, client_module, removed, temp)
    with zipfile.ZipFile(io.BufferedReader(RemoteFile(f"{url}/cRPGServer.zip"), 8 * 1024 * 1024)) as archive:
        for folder in ("DsAssetPackages", "SceneObj"):
            members = {}
            for member in archive.namelist():
                parts = member.split("/")
                if parts[0] == folder and len(parts) > 1 and parts[1]:
                    members.setdefault(parts[1], []).append(member)
            if not members:
                sys.exit(f"{url}/cRPGServer.zip has no {folder}")
            for name in missing_names(module, folder, set(members), removed):
                archive.extractall(temp, members[name])
                install(os.path.join(temp, folder, name), module, folder, name)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("target", choices=["client", "server"])
    parser.add_argument("game_path", nargs="?")
    parser.add_argument("--client", help="Bannerlord folder, whose maps replace the ones of the server")
    parser.add_argument("--url", default="https://c-rpg.eu")
    args = parser.parse_args()

    game_path = args.game_path or os.environ.get(f"MB_{args.target.upper()}_PATH")
    if not game_path:
        sys.exit(f"MB_{args.target.upper()}_PATH is not set")
    module = os.path.join(game_path, "Modules", "cRPG")
    if not os.path.isdir(module):
        sys.exit(f"{module} doesn't exist, build the mod first")
    removed = read_removed_names()

    # In the game folder to be on the same disk, and out of the module so that it is never deployed.
    with tempfile.TemporaryDirectory(prefix=".crpg-fetch-", dir=game_path) as temp:
        if args.target == "client":
            fetch_client(module, args.url, removed, temp)
        else:
            client_module = os.path.join(args.client, "Modules", "cRPG") if args.client else None
            fetch_server(module, args.url, removed, temp, client_module)


if __name__ == "__main__":
    main()
