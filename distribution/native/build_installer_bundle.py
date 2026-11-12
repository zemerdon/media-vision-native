#!/usr/bin/env python3
"""Build a reproducible native Proxmox installer bundle for a future release.

Local packaging ONLY; this script never publishes or alters an LXC.
"""

from __future__ import annotations

import argparse
import gzip
import io
import re
import tarfile
from pathlib import Path


FILES = (
    "proxmox/install-native.sh",
    "native/install-in-lxc.sh",
    "native/verify_release.py",
    "native/launch-native.sh",
    "native/switch-runtime-user.sh",
    "native/media-vision.service",
)


def bundle(source_distribution: Path, destination: Path) -> None:
    sources = {}
    for name in FILES:
        source = source_distribution / name
        if not source.is_file() or source.is_symlink():
            raise ValueError(f"missing/unsafe native installer source: {name}")
        sources[name] = source.read_bytes()
    destination.parent.mkdir(parents=True, exist_ok=True)
    # All member names and ownership are fixed. No host secrets, local paths,
    # timestamps, symlinks or generated source-tree garbage enter the bundle.
    with destination.open("xb") as output, gzip.GzipFile(fileobj=output, mode="wb", filename="", mtime=0) as compressor:
        with tarfile.open(fileobj=compressor, mode="w", format=tarfile.PAX_FORMAT) as archive:
            for name in FILES:
                payload = sources[name]
                info = tarfile.TarInfo(name)
                info.mode = 0o755 if name.endswith((".sh", ".py")) else 0o644
                info.uid = info.gid = 0
                info.uname = info.gname = ""
                info.mtime = 0
                info.size = len(payload)
                archive.addfile(info, io.BytesIO(payload))


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--version", required=True)
    parser.add_argument("--output-dir", type=Path, required=True)
    args = parser.parse_args()
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?", args.version):
        parser.error("invalid version")
    target = args.output_dir / f"media-vision-native-proxmox-{args.version}.tar.gz"
    bundle(Path(__file__).resolve().parents[1], target)
    print(target)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
