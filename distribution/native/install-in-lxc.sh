#!/usr/bin/env bash
# First-install Media Vision directly into an existing, empty Debian 13 LXC.
# This intentionally refuses to convert an existing Docker-managed install.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
VERIFY_RELEASE="${SCRIPT_DIR}/verify_release.py"
VERSION=""
CHANNEL="stable"
RUN_USER="media-vision"
PORT=9191
INSTALL_DIR=/opt/media-vision/app
CONFIG_DIR=/var/lib/media-vision/config
SERVICE_FILE=/etc/systemd/system/media-vision.service

usage() {
    printf '%s\n' 'Usage: install-in-lxc.sh --version VERSION [--channel develop|stable] [--run-user media-vision|root]'
    printf '%s\n' 'Installs a native systemd service from verified GitHub release assets.'
    printf '%s\n' 'For a NEW/EMPTY Debian 13 LXC only; does not convert Docker/AppData or alter mounts.'
}
die() { echo "ERROR: $*" >&2; exit 1; }

while [ "$#" -gt 0 ]; do
    case "$1" in
        --version) VERSION="${2:?}"; shift 2 ;;
        --run-user) [ "$#" -ge 2 ] || die "Missing user"; RUN_USER="$2"; shift 2 ;;
        --channel) CHANNEL="${2:?}"; shift 2 ;;
        -h|--help) usage; exit 0 ;;
        *) die "Unknown option: $1" ;;
    esac
done

[ "$(id -u)" -eq 0 ] || die 'Run as root inside the LXC'
[ "$(. /etc/os-release; echo "$ID:$VERSION_ID")" = 'debian:13' ] || die 'Debian 13 required'
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?$ ]] || die 'Invalid release version'
[[ "$CHANNEL" == develop || "$CHANNEL" == stable ]] || die 'Invalid channel'
[[ "$RUN_USER" == media-vision || "$RUN_USER" == root ]] || die "Invalid runtime user"
[ -f "$SCRIPT_DIR/switch-runtime-user.sh" ] || die "Missing runtime helper"
[ -f "$VERIFY_RELEASE" ] || die 'Release verifier is missing'

# The currently deployed Docker instance has persisted AppData in this LXC.
# Require a separately reviewed conversion/backup; never overwrite it here.
[ ! -e /opt/media-vision/compose.yml ] || die 'Existing Docker-managed install: conversion requires a separate procedure'
[ ! -e "$INSTALL_DIR" ] || die 'Existing native app installation: refusing overwrite'
[ ! -e "$SERVICE_FILE" ] || die 'Existing Media Vision systemd service: refusing overwrite'
if [ -d "$CONFIG_DIR" ] && [ -n "$(ls -A "$CONFIG_DIR")" ]; then
    die 'Existing AppData detected: conversion requires separate review'
fi
if command -v ss >/dev/null 2>&1 && ss -lnt | awk '{print $4}' | grep -Eq '(^|:)9191$'; then
    die 'Port 9191 is already listening'
fi

echo "Preparing native Media Vision v${VERSION} (${CHANNEL}) from GitHub Releases"
export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install -y --no-install-recommends ca-certificates libicu76 python3 tzdata curl

workdir="$(mktemp -d)"
trap 'rm -rf -- "$workdir"' EXIT
python3 "$VERIFY_RELEASE" --version "$VERSION" --channel "$CHANNEL" --output-dir "$workdir"
archive="$workdir/media-vision-app-${VERSION}-linux-x64.tar.gz"

# Reject traversal, symlinks, devices, and unexpected roots before extraction.
python3 - "$archive" "$workdir" <<'PY'
import pathlib
import sys
import tarfile

archive = pathlib.Path(sys.argv[1])
destination = pathlib.Path(sys.argv[2]) / "unpacked"
with tarfile.open(archive, "r:gz") as source:
    members = source.getmembers()
    if not members or len(members) > 5000:
        raise SystemExit("invalid archive member count")
    paths = [pathlib.PurePosixPath(member.name) for member in members]
    if any(not member.isfile() and not member.isdir() for member in members):
        raise SystemExit("release contains links/devices")
    if any(path.is_absolute() or ".." in path.parts or path.parts[0] != "MediaVision" for path in paths):
        raise SystemExit("release contains unsafe paths")
    if not {"MediaVision/MediaVision", "MediaVision/MediaVision.Update/MediaVision.Update"}.issubset({str(p) for p in paths}):
        raise SystemExit("release binaries missing")
    source.extractall(destination, filter="data")
PY

getent group media-vision >/dev/null || groupadd --system media-vision
getent passwd media-vision >/dev/null || useradd --system --gid media-vision --home-dir "$CONFIG_DIR" --shell /usr/sbin/nologin media-vision
RUN_GROUP="$(id -gn "$RUN_USER")"
install -d -m 0755 /opt/media-vision /etc/media-vision /usr/local/lib/media-vision
install -d -m 0750 -o "$RUN_USER" -g "$RUN_GROUP" "$CONFIG_DIR"
# Always create private configuration slots for later operator setup.
# Blank slots are explicitly supported; native service launches without API.
install -m 0400 -o "$RUN_USER" -g "$RUN_GROUP" /dev/null /etc/media-vision/metadata_api_key
install -m 0400 -o "$RUN_USER" -g "$RUN_GROUP" /dev/null /etc/media-vision/metadata_api_url
echo 'Metadata API is configured independently after first boot; installer does not accept API credentials.'

mv "$workdir/unpacked/MediaVision" "$INSTALL_DIR"
chown -R "$RUN_USER:$RUN_GROUP" "$INSTALL_DIR"
chmod 0755 "$INSTALL_DIR/MediaVision" "$INSTALL_DIR/MediaVision.Update/MediaVision.Update"

printf '<Config>\n  <Port>9191</Port>\n  <Branch>%s</Branch>\n  <UpdateMechanism>BuiltIn</UpdateMechanism>\n</Config>\n' "$CHANNEL" > "$CONFIG_DIR/config.xml"
chown "$RUN_USER:$RUN_GROUP" "$CONFIG_DIR/config.xml"
chmod 0640 "$CONFIG_DIR/config.xml"

install -m 0755 "$SCRIPT_DIR/launch-native.sh" /usr/local/lib/media-vision/launch-native.sh
install -m 0755 "$SCRIPT_DIR/switch-runtime-user.sh" /usr/local/lib/media-vision/switch-runtime-user.sh
install -m 0644 "$SCRIPT_DIR/media-vision.service" "$SERVICE_FILE"
/usr/local/lib/media-vision/switch-runtime-user.sh --user "$RUN_USER"
systemctl daemon-reload
systemctl enable --now media-vision.service
if ! curl -fsS --retry 12 --retry-delay 2 --retry-connrefused --max-time 4 http://127.0.0.1:9191/ping >/dev/null; then
    echo 'Media Vision did not pass health verification; preserving installation for diagnosis' >&2
    systemctl --no-pager --full status media-vision.service >&2 || true
    exit 1
fi
echo "Media Vision v${VERSION} native service healthy on port 9191; configuration: ${CONFIG_DIR}"
