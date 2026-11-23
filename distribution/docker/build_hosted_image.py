#!/usr/bin/env python3
from __future__ import annotations

import argparse
import re
import shutil
import subprocess
import tarfile
import tempfile
from datetime import datetime, timezone
from pathlib import Path

ARTIFACT_RE = re.compile(r"^media-vision-app-(?P<version>[0-9]+(?:\.[0-9]+){2,3})-(?P<runtime>linux-(?:x64|arm64))\.tar\.gz$")
PLATFORMS = {"linux-x64": "linux/amd64", "linux-arm64": "linux/arm64"}


def validate_artifact(path: Path) -> tuple[str, str]:
    match = ARTIFACT_RE.fullmatch(path.name)
    if not match:
        raise ValueError(f"unsupported Media Vision application artifact name: {path.name}")
    if not path.is_file() or path.stat().st_size <= 0:
        raise ValueError(f"application artifact does not exist or is empty: {path}")

    with tarfile.open(path, "r:gz") as archive:
        members = archive.getmembers()
        names = {member.name.rstrip("/") for member in members}
        for member in members:
            member_path = Path(member.name)
            if member_path.is_absolute() or ".." in member_path.parts:
                raise ValueError(f"unsafe path in application artifact: {member.name}")
            if member.issym() or member.islnk():
                raise ValueError(f"links are not allowed in application artifact: {member.name}")
        if "MediaVision/MediaVision" not in names:
            raise ValueError("application artifact is missing MediaVision/MediaVision")
        if "MediaVision/MediaVision.Update/MediaVision.Update" not in names:
            raise ValueError("application artifact is missing MediaVision.Update/MediaVision.Update")

        if match.group("runtime").startswith("linux-"):
            required_linux_files = {
                "MediaVision/MediaVision.Mono.dll",
                "MediaVision/Openur.Mono.Unix.dll",
                "MediaVision/libMono.Unix.so",
                "MediaVision/MediaVision.Update/MediaVision.Mono.dll",
                "MediaVision/MediaVision.Update/Openur.Mono.Unix.dll",
                "MediaVision/MediaVision.Update/libMono.Unix.so",
            }
            missing_linux_files = sorted(required_linux_files - names)
            if missing_linux_files:
                raise ValueError(
                    "application artifact is missing required Linux runtime files: "
                    + ", ".join(missing_linux_files)
                )

    return match.group("version"), match.group("runtime")


def build_image(artifact: Path, image: str, docker: str = "docker") -> None:
    version, runtime = validate_artifact(artifact)
    here = Path(__file__).resolve().parent
    runtime_dir = here / "runtime"
    platform = PLATFORMS[runtime]
    build_date = datetime.now(timezone.utc).isoformat().replace("+00:00", "Z")

    with tempfile.TemporaryDirectory(prefix="media-vision-docker-") as temp:
        context = Path(temp)
        shutil.copy2(artifact, context / "app.tar.gz")
        shutil.copy2(runtime_dir / "Dockerfile", context / "Dockerfile")
        shutil.copy2(runtime_dir / "entrypoint.sh", context / "entrypoint.sh")
        command = [
            docker,
            "build",
            "--platform",
            platform,
            "--build-arg",
            f"VERSION={version}",
            "--build-arg",
            "VCS_REF=local-unpublished",
            "--build-arg",
            f"BUILD_DATE={build_date}",
            "--label",
            f"org.opencontainers.image.version={version}",
            "-t",
            image,
            str(context),
        ]
        subprocess.run(command, check=True)


def main() -> int:
    parser = argparse.ArgumentParser(description="Build the Media Vision Hosted Metadata container image locally. This command never pushes an image.")
    parser.add_argument("--artifact", required=True, type=Path)
    parser.add_argument("--image", required=True)
    parser.add_argument("--docker", default="docker")
    args = parser.parse_args()
    build_image(args.artifact.resolve(), args.image, args.docker)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
