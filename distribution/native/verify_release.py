#!/usr/bin/env python3
"""Verify and stage one official Media Vision native Linux release.

The only accepted source is the versioned public GitHub release manifest.
Nothing in this module installs, starts, stops, or modifies a runtime.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import urllib.request
from pathlib import Path


REPOSITORY = "zemerdon/media-vision-native"
VERSION_RE = re.compile(r"[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?\Z")
SHA_RE = re.compile(r"[a-f0-9]{64}\Z")


def validate_manifest(manifest: dict, version: str, channel: str) -> dict:
    if not VERSION_RE.fullmatch(version):
        raise ValueError("invalid release version")
    if channel not in ("develop", "stable"):
        raise ValueError("invalid release channel")
    if manifest.get("schemaVersion") != 1 or manifest.get("product") != "Media Vision":
        raise ValueError("not a Media Vision release manifest")
    if manifest.get("repository") != REPOSITORY:
        raise ValueError("unexpected release repository")
    release = manifest.get("release") or {}
    if (release.get("version"), release.get("tag"), release.get("channel")) != (
        version, f"v{version}", channel
    ):
        raise ValueError("release version, tag or channel mismatch")
    matches = [
        item for item in manifest.get("artifacts", [])
        if item.get("component") == "app" and item.get("os") == "linux"
        and item.get("arch") == "x64" and item.get("format") == "tar.gz"
    ]
    if len(matches) != 1:
        raise ValueError("expected exactly one Linux x64 native app artifact")
    artifact = matches[0]
    name = f"media-vision-app-{version}-linux-x64.tar.gz"
    url = f"https://github.com/{REPOSITORY}/releases/download/v{version}/{name}"
    if artifact.get("fileName") != name or artifact.get("url") != url:
        raise ValueError("unexpected artifact identity or URL")
    if not SHA_RE.fullmatch(str(artifact.get("sha256", ""))):
        raise ValueError("missing/invalid artifact SHA256")
    size = artifact.get("size")
    if type(size) is not int or not (1000 <= size <= 2 * 1024 ** 3):
        raise ValueError("invalid artifact size")
    return artifact


def download_exact(url: str, destination: Path, expected_size: int, expected_sha: str) -> None:
    digest = hashlib.sha256()
    count = 0
    # The URL has already been checked against the exact official release asset.
    with urllib.request.urlopen(url, timeout=45) as source, destination.open("xb") as target:
        while block := source.read(1024 * 1024):
            count += len(block)
            if count > expected_size:
                raise ValueError("release artifact exceeds expected size")
            digest.update(block)
            target.write(block)
    if count != expected_size or digest.hexdigest() != expected_sha:
        raise ValueError("release artifact size/SHA256 mismatch")


def stage(version: str, channel: str, output_dir: Path) -> tuple[Path, dict]:
    if not VERSION_RE.fullmatch(version) or channel not in ("develop", "stable"):
        raise ValueError("invalid version/channel")
    manifest_url = f"https://github.com/{REPOSITORY}/releases/download/v{version}/release-manifest.json"
    with urllib.request.urlopen(manifest_url, timeout=45) as response:
        manifest_bytes = response.read(1024 * 1024 + 1)
    if len(manifest_bytes) > 1024 * 1024:
        raise ValueError("release manifest is too large")
    manifest = json.loads(manifest_bytes)
    artifact = validate_manifest(manifest, version, channel)
    output_dir.mkdir(mode=0o700, parents=True, exist_ok=True)
    target = output_dir / artifact["fileName"]
    if target.exists():
        raise FileExistsError(f"refusing to overwrite {target}")
    try:
        download_exact(artifact["url"], target, artifact["size"], artifact["sha256"])
    except Exception:
        target.unlink(missing_ok=True)
        raise
    return target, manifest


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--version", required=True)
    parser.add_argument("--channel", default="stable", choices=("develop", "stable"))
    parser.add_argument("--output-dir", type=Path, required=True)
    args = parser.parse_args()
    target, manifest = stage(args.version, args.channel, args.output_dir)
    print(json.dumps({
        "archive": str(target),
        "sha256": validate_manifest(manifest, args.version, args.channel)["sha256"],
        "version": args.version,
        "channel": args.channel,
    }, sort_keys=True))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
