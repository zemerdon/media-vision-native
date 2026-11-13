#!/usr/bin/env python3
"""Generate the Media Vision release-manifest.json contract.

This tool is intentionally local-only: it hashes existing artifacts and writes
a manifest. It does not create GitHub releases, upload assets, push images, or
perform any network operation.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import tempfile
from datetime import datetime, timezone
from pathlib import Path
from urllib.parse import quote

VERSION_RE = re.compile(r"^[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?$")
CHANNEL_RE = re.compile(r"^[a-z][a-z0-9-]*$")
COMMIT_RE = re.compile(r"^[0-9a-f]{40}$")
REPOSITORY_RE = re.compile(r"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$")
SAFE_FILENAME_RE = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]*$")

COMPONENTS = {"app", "metadata", "proxmox-installer", "compose"}
OPERATING_SYSTEMS = {"linux", "windows", "macos", "freebsd", "any"}
ARCHITECTURES = {"x64", "x86", "arm", "arm64", "any"}
FORMATS = {"tar.gz", "zip", "shell", "yaml"}
LIBCS = {"glibc", "musl", "none"}


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def require(pattern: re.Pattern[str], value: str, label: str) -> str:
    if not pattern.fullmatch(value):
        raise ValueError(f"invalid {label}: {value!r}")
    return value


def parse_artifact(spec: str, repository: str, tag: str) -> dict:
    # component,runtime,os,arch,format,path[,libc]
    parts = spec.split(",")
    if len(parts) not in (6, 7):
        raise ValueError(
            "artifact must be component,runtime,os,arch,format,path[,libc]"
        )

    component, runtime, os_name, arch, artifact_format, raw_path = parts[:6]
    libc = parts[6] if len(parts) == 7 else None

    if component not in COMPONENTS:
        raise ValueError(f"unsupported artifact component: {component}")
    if os_name not in OPERATING_SYSTEMS:
        raise ValueError(f"unsupported artifact OS: {os_name}")
    if arch not in ARCHITECTURES:
        raise ValueError(f"unsupported artifact architecture: {arch}")
    if artifact_format not in FORMATS:
        raise ValueError(f"unsupported artifact format: {artifact_format}")
    if libc is not None and libc not in LIBCS:
        raise ValueError(f"unsupported libc: {libc}")

    runtime = runtime.strip()
    if not re.fullmatch(r"[a-z0-9][a-z0-9.-]*", runtime):
        raise ValueError(f"invalid runtime: {runtime!r}")

    path = Path(raw_path).expanduser().resolve()
    if not path.is_file():
        raise ValueError(f"artifact does not exist: {path}")
    if path.stat().st_size <= 0:
        raise ValueError(f"artifact is empty: {path}")
    if not SAFE_FILENAME_RE.fullmatch(path.name):
        raise ValueError(f"unsafe release asset filename: {path.name!r}")

    artifact = {
        "component": component,
        "runtime": runtime,
        "os": os_name,
        "arch": arch,
        "format": artifact_format,
        "fileName": path.name,
        "size": path.stat().st_size,
        "sha256": sha256_file(path),
        "url": (
            f"https://github.com/{repository}/releases/download/"
            f"{quote(tag, safe='')}/{quote(path.name, safe='')}"
        ),
    }

    if libc is not None:
        artifact["libc"] = libc

    return artifact


def parse_container(spec: str, version: str) -> dict:
    # component,image,digest[,tag]
    parts = spec.split(",")
    if len(parts) not in (3, 4):
        raise ValueError("container must be component,image,digest[,tag]")

    component, image, digest = parts[:3]
    tag = parts[3] if len(parts) == 4 else version

    if component not in {"app", "metadata"}:
        raise ValueError(f"unsupported container component: {component}")
    if not re.fullmatch(r"ghcr\.io/[a-z0-9_.-]+/[a-z0-9_.-]+", image):
        raise ValueError(f"invalid GHCR image: {image!r}")
    if not re.fullmatch(r"sha256:[0-9a-f]{64}", digest):
        raise ValueError(f"invalid container digest: {digest!r}")
    if not SAFE_FILENAME_RE.fullmatch(tag):
        raise ValueError(f"invalid container tag: {tag!r}")

    return {
        "component": component,
        "image": image,
        "tag": tag,
        "digest": digest,
    }


def build_manifest(
    *,
    repository: str,
    version: str,
    channel: str,
    commit: str,
    published_at: str,
    artifact_specs: list[str],
    container_specs: list[str] | None = None,
) -> dict:
    require(REPOSITORY_RE, repository, "repository")
    require(VERSION_RE, version, "version")
    require(CHANNEL_RE, channel, "channel")
    require(COMMIT_RE, commit, "commit")

    tag = f"v{version}"

    try:
        parsed_time = datetime.fromisoformat(published_at.replace("Z", "+00:00"))
    except ValueError as exc:
        raise ValueError(f"invalid published-at timestamp: {published_at!r}") from exc

    if parsed_time.tzinfo is None:
        raise ValueError("published-at must include a timezone")

    published_at = parsed_time.astimezone(timezone.utc).isoformat().replace("+00:00", "Z")
    artifacts = [parse_artifact(spec, repository, tag) for spec in artifact_specs]

    identities = [(item["component"], item["runtime"]) for item in artifacts]
    if len(identities) != len(set(identities)):
        raise ValueError("duplicate component/runtime artifact identity")

    filenames = [item["fileName"] for item in artifacts]
    if len(filenames) != len(set(filenames)):
        raise ValueError("duplicate release asset filename")

    manifest = {
        "schemaVersion": 1,
        "product": "Media Vision",
        "repository": repository,
        "release": {
            "version": version,
            "tag": tag,
            "channel": channel,
            "commit": commit,
            "publishedAt": published_at,
            "notesUrl": f"https://github.com/{repository}/releases/tag/{quote(tag, safe='')}",
        },
        "artifacts": sorted(
            artifacts,
            key=lambda item: (item["component"], item["runtime"], item["fileName"]),
        ),
    }

    containers = [
        parse_container(spec, version) for spec in (container_specs or [])
    ]
    if containers:
        components = [item["component"] for item in containers]
        if len(components) != len(set(components)):
            raise ValueError("duplicate container component")
        manifest["containers"] = sorted(containers, key=lambda item: item["component"])

    return manifest


def atomic_write_json(path: Path, value: dict) -> None:
    path = path.resolve()
    path.parent.mkdir(parents=True, exist_ok=True)

    with tempfile.NamedTemporaryFile(
        mode="w",
        encoding="utf-8",
        dir=path.parent,
        prefix=path.name + ".",
        suffix=".tmp",
        delete=False,
    ) as handle:
        json.dump(value, handle, indent=2, sort_keys=False)
        handle.write("\n")
        temp_name = handle.name

    os.replace(temp_name, path)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--repository", required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--channel", required=True)
    parser.add_argument("--commit", required=True)
    parser.add_argument(
        "--published-at",
        default=datetime.now(timezone.utc).isoformat().replace("+00:00", "Z"),
    )
    parser.add_argument(
        "--artifact",
        action="append",
        default=[],
        help="component,runtime,os,arch,format,path[,libc]",
    )
    parser.add_argument(
        "--container",
        action="append",
        default=[],
        help="component,image,digest[,tag]",
    )
    parser.add_argument("--output", required=True)

    args = parser.parse_args()

    if not args.artifact:
        parser.error("at least one --artifact is required")

    try:
        manifest = build_manifest(
            repository=args.repository,
            version=args.version,
            channel=args.channel,
            commit=args.commit,
            published_at=args.published_at,
            artifact_specs=args.artifact,
            container_specs=args.container,
        )
        atomic_write_json(Path(args.output), manifest)
    except ValueError as exc:
        parser.error(str(exc))

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
