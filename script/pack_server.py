"""Packs the cRPG folder of the dedicated server in cRPGServer.zip.

The files are compressed in parallel. A file that didn't change gives the same bytes at each run, so that rsync only uploads
the others.

  python pack_server.py "<cRPG folder>" <zip> [name of a file or folder to leave out]...
"""

import os
import sys
import zipfile
import zlib
from concurrent.futures import ThreadPoolExecutor


def list_files(module, excluded):
    for name in sorted(set(os.listdir(module)) - excluded):
        path = os.path.join(module, name)
        if os.path.isfile(path):
            yield path
        for root, folders, names in os.walk(path):
            folders.sort()
            yield from (os.path.join(root, file) for file in sorted(names))


def compress(module, path):
    info = zipfile.ZipInfo.from_file(path, os.path.relpath(path, module))
    info.compress_type = zipfile.ZIP_DEFLATED
    with open(path, "rb") as file:
        data = file.read()
    compressor = zlib.compressobj(6, zlib.DEFLATED, -15)
    compressed = compressor.compress(data) + compressor.flush()
    info.CRC, info.file_size, info.compress_size = zlib.crc32(data), len(data), len(compressed)
    return info, compressed


def main():
    module, target, excluded = sys.argv[1], sys.argv[2], set(sys.argv[3:])
    with zipfile.ZipFile(target, "w") as archive, ThreadPoolExecutor(os.cpu_count()) as pool:
        # zipfile can only compress the files one by one, so the entries are written here.
        for info, compressed in pool.map(lambda path: compress(module, path), list_files(module, excluded)):
            info.header_offset = archive.fp.tell()
            archive.fp.write(info.FileHeader(zip64=False))
            archive.fp.write(compressed)
            archive.start_dir = archive.fp.tell()
            archive.filelist.append(info)
            archive.NameToInfo[info.filename] = info
            archive._didModify = True


if __name__ == "__main__":
    main()
