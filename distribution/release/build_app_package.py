#!/usr/bin/env python3
import argparse
import json
import platform
import subprocess
import gzip
import hashlib
import os
import re
import tarfile
from pathlib import Path

RUNTIME_PATTERN = re.compile(
    r"^(linux|linux-musl|win|osx|freebsd)-"
    r"(x64|x86|arm|arm64)$"
)

FORBIDDEN_SUFFIXES = (
    ".db",
    ".db-shm",
    ".db-wal",
    ".building",
    ".tsv",
    ".tsv.gz",
    ".key",
    ".pem",
    ".pfx",
)

FORBIDDEN_NAMES = {
    "config.xml",
    "metadata-service.env",
    "series-vision-metadata.env",
    "media-vision-metadata.env",
    ".env",
}


def validate_source(source_dir: Path, runtime: str) -> list[Path]:
    if not RUNTIME_PATTERN.fullmatch(runtime):
        raise ValueError(f"Unsupported application runtime: {runtime}")

    if not source_dir.is_dir():
        raise ValueError(f"Application source directory does not exist: {source_dir}")

    if source_dir.name != "MediaVision":
        raise ValueError(
            "Application package source directory must retain the internal MediaVision root "
            "as the Media Vision product root."
        )

    app = source_dir / ("MediaVision.exe" if runtime.startswith("win-") else "MediaVision")
    if not app.is_file():
        raise ValueError(f"Application executable is missing: {app}")

    update_dir = source_dir / "MediaVision.Update"
    update_exe = update_dir / (
        "MediaVision.Update.exe" if runtime.startswith("win-") else "MediaVision.Update"
    )
    if not update_exe.is_file():
        raise ValueError(f"Update client executable is missing: {update_exe}")

    if runtime.startswith(("linux-", "linux-musl-")):
        required_linux_files = [
            source_dir / "MediaVision.Mono.dll",
            source_dir / "Openur.Mono.Unix.dll",
            source_dir / "libMono.Unix.so",
            update_dir / "MediaVision.Mono.dll",
            update_dir / "Openur.Mono.Unix.dll",
            update_dir / "libMono.Unix.so",
        ]
        missing_linux_files = [
            path.relative_to(source_dir)
            for path in required_linux_files
            if not path.is_file()
        ]
        if missing_linux_files:
            missing = ", ".join(
                path.as_posix() for path in missing_linux_files
            )
            raise ValueError(
                "Linux application package is missing required runtime files: "
                f"{missing}"
            )

    if runtime.startswith(("linux-", "linux-musl-")):
        # The native installer moves this updater into /tmp before running it.
        # A framework-dependent updater can work on a developer machine with
        # a global SDK yet fail on production LXCs without a system dotnet.
        # Fail CLOSED at the official release-packaging boundary.
        portable_runtime = (
            "libhostfxr.so",
            "libhostpolicy.so",
            "libcoreclr.so",
            "libclrjit.so",
            "System.Private.CoreLib.dll",
            "MediaVision.Update.deps.json",
            "MediaVision.Update.runtimeconfig.json",
        )
        missing = [name for name in portable_runtime if not (update_dir / name).is_file()]
        if missing:
            raise ValueError(
                "Linux updater must be self-contained before packaging; missing: "
                + ", ".join(missing)
            )
        try:
            runtime_config = json.loads(
                (update_dir / "MediaVision.Update.runtimeconfig.json").read_text()
            )["runtimeOptions"]
        except (OSError, ValueError, KeyError, TypeError) as exc:
            raise ValueError("Invalid native updater runtimeconfig.json") from exc

        included = runtime_config.get("includedFrameworks")
        if (
            not isinstance(included, list)
            or not any(
                isinstance(entry, dict) and entry.get("name") == "Microsoft.NETCore.App"
                for entry in included
            )
            or runtime_config.get("framework") is not None
            or runtime_config.get("frameworks") is not None
        ):
            raise ValueError(
                "Linux updater must be self-contained: framework-dependent runtimeconfig rejected"
            )

    # Run the ACTUAL detached updater before publishing any linux-x64
    # release: no global .NET or ambient SDK paths may rescue a bad build.
    if runtime == "linux-x64" and platform.system() == "Linux" and platform.machine() in ("x86_64", "amd64"):
        smoke_env = os.environ.copy()
        smoke_env["DOTNET_ROOT"] = "/__media_vision_no_system_dotnet__"
        smoke_env["DOTNET_ROOT_X64"] = "/__media_vision_no_system_dotnet__"
        smoke_env["DOTNET_MULTILEVEL_LOOKUP"] = "0"
        smoke_env["PATH"] = "/usr/bin:/bin"
        smoke_env.pop("LD_LIBRARY_PATH", None)
        smoke_env.pop("LD_PRELOAD", None)
        try:
            smoke = subprocess.run(
                [str(update_exe), "--self-test-runtime"],
                cwd=update_dir, env=smoke_env, capture_output=True,
                text=True, timeout=20, check=False,
            )
        except (OSError, subprocess.TimeoutExpired) as exc:
            raise ValueError("Detached updater runtime self-test failed") from exc
        if smoke.returncode != 0 or smoke.stdout.strip() != "MEDIA_VISION_UPDATER_RUNTIME_OK":
            raise ValueError(
                "Detached updater runtime self-test failed: "
                + (smoke.stderr or smoke.stdout or f"exit {smoke.returncode}")[:320]
            )

    if not (source_dir / "UI" / "index.html").is_file():
        raise ValueError("Application package is missing UI/index.html")

    files = []
    for path in sorted(source_dir.rglob("*"), key=lambda item: item.as_posix()):
        if path.is_symlink():
            raise ValueError(f"Symlinks are not allowed in application artifacts: {path}")

        if not path.is_file():
            continue

        lower = path.name.lower()
        relative = path.relative_to(source_dir)

        if lower.endswith(".pdb") or ".bak." in lower:
            continue

        if lower in FORBIDDEN_NAMES or lower.endswith(FORBIDDEN_SUFFIXES):
            raise ValueError(
                f"Forbidden runtime/data/secret file in application package: {relative}"
            )

        files.append(path)

    return files


def verify_ui_build(source_dir: Path, ui_build_dir: Path) -> None:
    """Match the *entire* packaged UI to an independently built UI tree."""
    if not ui_build_dir.is_dir() or not (ui_build_dir / "index.html").is_file():
        raise ValueError("Expected UI build directory is missing index.html")

    packaged_ui = source_dir / "UI"
    if ui_build_dir.is_symlink() or ui_build_dir.resolve().is_relative_to(source_dir.resolve()):
        raise ValueError("Expected UI build must be independent of packaged source tree")

    def file_inventory(root: Path) -> dict[Path, Path]:
        paths = {}
        for path in root.rglob("*"):
            if path.is_symlink():
                raise ValueError(f"UI assets must not contain symlinks: {path}")
            if path.is_file():
                paths[path.relative_to(root)] = path
        return paths

    expected = file_inventory(ui_build_dir)
    packaged = file_inventory(packaged_ui)

    missing = sorted(set(expected) - set(packaged))
    if missing:
        raise ValueError(f"Packaged UI asset is missing: {missing[0]}")

    unexpected = sorted(set(packaged) - set(expected))
    if unexpected:
        raise ValueError(f"Packaged UI has unexpected/stale asset: {unexpected[0]}")

    for relative, original in expected.items():
        candidate = packaged[relative]
        if original.stat().st_size != candidate.stat().st_size:
            raise ValueError(f"Packaged UI asset differs from expected build: {relative}")

        def digest(path: Path) -> bytes:
            hasher = hashlib.sha256()
            with path.open("rb") as stream:
                for block in iter(lambda: stream.read(1024 * 1024), b""):
                    hasher.update(block)
            return hasher.digest()

        if digest(original) != digest(candidate):
            raise ValueError(f"Packaged UI asset differs from expected build: {relative}")


def mode_for(relative: Path, runtime: str) -> int:
    if runtime.startswith("win-"):
        return 0o644

    posix = relative.as_posix()
    if posix in {
        "MediaVision",
        "ffprobe",
        "MediaVision.Update/MediaVision.Update",
    }:
        return 0o755

    return 0o644


def add_deterministic_tree(
    tar: tarfile.TarFile,
    source_dir: Path,
    files: list[Path],
    runtime: str,
) -> None:
    root = tarfile.TarInfo("MediaVision")
    root.type = tarfile.DIRTYPE
    root.mode = 0o755
    root.uid = root.gid = 0
    root.uname = root.gname = "root"
    root.mtime = 0
    tar.addfile(root)

    directories = {
        path.parent.relative_to(source_dir)
        for path in files
        if path.parent != source_dir
    }

    expanded_directories = set()
    for directory in directories:
        current = directory
        while current.parts:
            expanded_directories.add(current)
            current = current.parent

    for directory in sorted(expanded_directories, key=lambda item: item.as_posix()):
        info = tarfile.TarInfo((Path("MediaVision") / directory).as_posix())
        info.type = tarfile.DIRTYPE
        info.mode = 0o755
        info.uid = info.gid = 0
        info.uname = info.gname = "root"
        info.mtime = 0
        tar.addfile(info)

    for path in files:
        relative = path.relative_to(source_dir)
        info = tar.gettarinfo(str(path), (Path("MediaVision") / relative).as_posix())
        info.uid = info.gid = 0
        info.uname = info.gname = "root"
        info.mtime = 0
        info.mode = mode_for(relative, runtime)

        with path.open("rb") as handle:
            tar.addfile(info, handle)


def build_package(
    source_dir: Path,
    output: Path,
    version: str,
    runtime: str,
    ui_build_dir: Path,
) -> Path:
    files = validate_source(source_dir, runtime)
    verify_ui_build(source_dir, ui_build_dir)

    expected_name = f"media-vision-app-{version}-{runtime}.tar.gz"
    if output.name != expected_name:
        raise ValueError(
            f"Application artifact must be named {expected_name}, got {output.name}"
        )

    output.parent.mkdir(parents=True, exist_ok=True)

    with output.open("wb") as raw:
        with gzip.GzipFile(filename="", mode="wb", fileobj=raw, mtime=0) as gz:
            with tarfile.open(fileobj=gz, mode="w", format=tarfile.PAX_FORMAT) as tar:
                add_deterministic_tree(tar, source_dir, files, runtime)

    return output


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Build a deterministic Media Vision application artifact."
    )
    parser.add_argument("--source-dir", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--version", required=True)
    parser.add_argument("--runtime", required=True)
    parser.add_argument(
        "--ui-build-dir",
        type=Path,
        help="Verify packaged UI assets against the freshly compiled webpack output",
    )
    args = parser.parse_args()
    if args.ui_build_dir is None:
        parser.error(
            "--ui-build-dir is required for official application packaging "
            "to reject stale or mixed frontend assets"
        )

    result = build_package(
        args.source_dir.resolve(),
        args.output.resolve(),
        args.version,
        args.runtime,
        args.ui_build_dir.resolve() if args.ui_build_dir is not None else None,
    )
    print(result)


if __name__ == "__main__":
    main()
