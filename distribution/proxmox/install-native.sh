#!/usr/bin/env bash
# Create a NEW Debian 13 LXC running Media Vision directly via systemd.
# This deliberately does not inspect, modify, stop or replace an existing VMID.
set -euo pipefail

# New Proxmox LXC system files must not inherit a private 0077 mask.
# Credentials retain explicit 0600 permissions in their own private paths.
umask 022

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
NATIVE_DIR="${SCRIPT_DIR}/../native"
VMID=""
STORAGE=""
TEMPLATE_STORAGE=local
HOSTNAME=media-vision
BRIDGE=vmbr0
IP_CONFIG=dhcp
GATEWAY=""
NAMESERVER=""
TIMEZONE=Australia/Brisbane
ROOT_SSH=no
ROOT_PASSWORD_FILE=""
DISK_GIB=16
CORES=4
MEMORY_MIB=4096
SWAP_MIB=512
VERSION=""
CHANNEL=stable
RUN_USER=media-vision

die() { echo "ERROR: $*" >&2; exit 1; }
usage() {
    cat <<'EOF'
Usage: install-native.sh --vmid ID --storage NAME --version VERSION [options]

Creates a NEW unprivileged Debian 13 LXC with native Media Vision/systemd.
No Docker engine, Compose, GHCR image or IMDb dataset is installed.

Options:
  --template-storage NAME  Debian template storage (default: local)
  --hostname NAME          LXC hostname (default: media-vision)
  --bridge NAME            Proxmox network bridge (default: vmbr0)
  --ip dhcp|CIDR           IPv4 address (default: dhcp)
  --gateway IP             Required with a static IP
  --nameserver IP          Optional DNS server
  --disk-size GiB          Root disk (default/minimum: 16)
  --cores N                CPU cores (default: 4)
  --memory MiB             RAM (default: 4096)
  --swap MiB               Swap (default: 512)
  --timezone REGION/CITY    LXC timezone (default: Australia/Brisbane)
  --root-ssh yes|no        Enable optional root password SSH (default: no)
  --root-password-file FILE Root password file (required with --root-ssh yes)
  --channel develop|stable Release channel (default: stable)
  --run-user media-vision|root Runtime user (default: media-vision)

The script refuses existing VMIDs; it never destroys containers. It does
not configure media mounts. Configure binds through Proxmox after installation
and register the LXC-visible paths as root folders inside Media Vision.
EOF
}

while [ "$#" -gt 0 ]; do
    case "$1" in
        --vmid) VMID="${2:?}"; shift 2 ;;
        --storage) STORAGE="${2:?}"; shift 2 ;;
        --template-storage) TEMPLATE_STORAGE="${2:?}"; shift 2 ;;
        --hostname) HOSTNAME="${2:?}"; shift 2 ;;
        --bridge) BRIDGE="${2:?}"; shift 2 ;;
        --ip) IP_CONFIG="${2:?}"; shift 2 ;;
        --gateway) GATEWAY="${2:?}"; shift 2 ;;
        --nameserver) NAMESERVER="${2:?}"; shift 2 ;;
        --timezone) TIMEZONE="${2:?}"; shift 2 ;;
        --root-ssh) ROOT_SSH="${2:?}"; shift 2 ;;
        --root-password-file) ROOT_PASSWORD_FILE="${2:?}"; shift 2 ;;
        --disk-size) DISK_GIB="${2:?}"; shift 2 ;;
        --cores) CORES="${2:?}"; shift 2 ;;
        --memory) MEMORY_MIB="${2:?}"; shift 2 ;;
        --swap) SWAP_MIB="${2:?}"; shift 2 ;;
        --version) VERSION="${2:?}"; shift 2 ;;
        --run-user) [ "$#" -ge 2 ] || die "Missing user"; RUN_USER="$2"; shift 2 ;;
        --channel) CHANNEL="${2:?}"; shift 2 ;;
        -h|--help) usage; exit 0 ;;
        *) die "Unknown argument: $1" ;;
    esac
done

[ "$(id -u)" -eq 0 ] || die 'Run as root on the Proxmox host'
for required in pct pveam pvesm pvesh curl python3; do
    command -v "$required" >/dev/null || die "Missing Proxmox requirement: $required"
done
[[ "$VMID" =~ ^[0-9]+$ ]] || die 'A numeric --vmid is required'
[ -n "$STORAGE" ] || die '--storage is required'
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?$ ]] || die 'A valid --version is required'
[[ "$RUN_USER" == media-vision || "$RUN_USER" == root ]] || die "Runtime user must be media-vision or root"
[[ "$CHANNEL" == develop || "$CHANNEL" == stable ]] || die 'Invalid channel'
[[ "$DISK_GIB" =~ ^[0-9]+$ ]] && [ "$DISK_GIB" -ge 16 ] || die 'Root disk must be at least 16 GiB'
[[ "$CORES" =~ ^[1-9][0-9]*$ ]] || die 'Invalid CPU count'
[[ "$MEMORY_MIB" =~ ^[1-9][0-9]*$ ]] || die 'Invalid memory'
[[ "$SWAP_MIB" =~ ^[0-9]+$ ]] || die 'Invalid swap'
[ -z "$GATEWAY" ] || [ "$IP_CONFIG" != dhcp ] || die 'Gateway is only for static IP'
[ "$IP_CONFIG" = dhcp ] || [ -n "$GATEWAY" ] || die 'Static IP requires --gateway'
[[ "$HOSTNAME" =~ ^[A-Za-z0-9][A-Za-z0-9.-]*$ ]] || die 'Invalid LXC hostname'
[[ "$BRIDGE" =~ ^[A-Za-z0-9_.-]+$ ]] || die 'Invalid network bridge'
[[ "$TIMEZONE" =~ ^[A-Za-z0-9_+./-]+$ ]] && [[ "$TIMEZONE" != /* && "$TIMEZONE" != *..* ]] || die 'Invalid timezone'
[ -f "/usr/share/zoneinfo/$TIMEZONE" ] || die 'Unknown timezone'
[[ "$ROOT_SSH" == yes || "$ROOT_SSH" == no ]] || die 'Invalid root SSH option'
if [ "$ROOT_SSH" = yes ]; then
    [ -n "$ROOT_PASSWORD_FILE" ] && [ -f "$ROOT_PASSWORD_FILE" ] && [ -s "$ROOT_PASSWORD_FILE" ] && [ ! -L "$ROOT_PASSWORD_FILE" ] ||
        die 'Root SSH requires a nonempty, regular password file'
    [ "$(stat -c %a "$ROOT_PASSWORD_FILE")" = 600 ] || die 'Root password file must have permissions 0600'
fi
if [ "$IP_CONFIG" != dhcp ]; then
    [[ "$IP_CONFIG" =~ ^[0-9.]+/[0-9]+$ ]] || die 'Invalid static IPv4 CIDR'
    [[ "$GATEWAY" =~ ^[0-9.]+$ ]] || die 'Invalid static IPv4 gateway'
fi

for file in install-in-lxc.sh verify_release.py launch-native.sh switch-runtime-user.sh media-vision.service; do
    [ -r "${NATIVE_DIR}/${file}" ] || die "Missing native installer companion: ${file}"
done

# Fail closed on cluster-wide LXC/QEMU VMID collisions (Sonarr reference).
cluster_json="$(pvesh get /cluster/resources --type vm --output-format json)" ||
    die 'Cannot verify Proxmox cluster VMID inventory'
if ! python3 -c '
import json,sys
try:
    entries=json.load(sys.stdin)
    assert isinstance(entries,list)
    assert all(isinstance(x,dict) for x in entries)
except (ValueError,AssertionError):
    sys.exit(2)
sys.exit(1 if any(str(x.get("vmid"))==sys.argv[1] for x in entries) else 0)
' "$VMID" <<<"$cluster_json"; then
    die "VMID $VMID is taken or cluster inventory is invalid"
fi
if pct status "$VMID" >/dev/null 2>&1; then
    die "VMID $VMID already exists; refusing to overwrite or convert it"
fi
pvesm status -storage "$STORAGE" >/dev/null || die "Unknown LXC storage: $STORAGE"
pvesm status -storage "$TEMPLATE_STORAGE" >/dev/null || die "Unknown template storage: $TEMPLATE_STORAGE"

template="$(pveam list "$TEMPLATE_STORAGE" 2>/dev/null | awk '$1 ~ /debian-13-standard_/ {sub(/^.*vztmpl\//, "", $1); print $1}' | sort -V | tail -1)"
if [ -z "$template" ]; then
    pveam update >/dev/null
    template="$(pveam available --section system | awk '$2 ~ /^debian-13-standard_/ {print $2}' | sort -V | tail -1)"
    [ -n "$template" ] || die 'No Debian 13 template is available'
    pveam download "$TEMPLATE_STORAGE" "$template"
fi

network="name=eth0,bridge=${BRIDGE},ip=${IP_CONFIG}"
[ "$IP_CONFIG" = dhcp ] || network="${network},gw=${GATEWAY}"
extra=()
[ -z "$NAMESERVER" ] || extra+=(--nameserver "$NAMESERVER")

echo "Creating NEW native Media Vision LXC ${VMID} (${VERSION}, ${CHANNEL})"
pct create "$VMID" "${TEMPLATE_STORAGE}:vztmpl/${template}" \
    --hostname "$HOSTNAME" --ostype debian --unprivileged 1 \
    --cores "$CORES" --memory "$MEMORY_MIB" --swap "$SWAP_MIB" \
    --rootfs "${STORAGE}:${DISK_GIB}" --net0 "$network" --features nesting=1 --onboot 1 \
    "${extra[@]}"

pct start "$VMID"

# Fail fast if the fresh container's /etc is not traversable by system users.
# Do not run apt, modify existing containers, or mask a bad template extraction.
pct exec "$VMID" -- bash -c '
    mode="$(stat -c %a /etc)"
    owner="$(stat -c %u:%g /etc)"
    if [ "$mode" != 755 ] || [ "$owner" != 0:0 ]; then
        echo "ERROR: New LXC /etc has mode=$mode owner=$owner (expected 755, 0:0)" >&2
        exit 1
    fi
' || die "New LXC $VMID /etc permissions invalid; left intact for diagnosis"

# Copy only first-party scripts and an operator-provided secret into this
# NEW instance. The LXC is preserved for diagnosis on any subsequent error.
# Wait for guest apt/network readiness before running the native installer.
ready=no
for attempt in $(seq 1 60); do
    if pct exec "$VMID" -- bash -lc 'getent hosts deb.debian.org >/dev/null && apt-get update -qq >/dev/null 2>&1'; then
        ready=yes
        break
    fi
    sleep 2
done
[ "$ready" = yes ] || die "LXC $VMID network/apt not ready; left intact"

# Configure guest settings only after the new LXC network and apt are ready.
pct exec "$VMID" -- apt-get install -y --no-install-recommends tzdata >/dev/null
pct exec "$VMID" -- bash -c 'test -f "/usr/share/zoneinfo/$1" && ln -snf "/usr/share/zoneinfo/$1" /etc/localtime && printf "%s\n" "$1" > /etc/timezone' bash "$TIMEZONE" ||
    die "Could not set guest timezone"

if [ "$ROOT_SSH" = yes ]; then
    pct exec "$VMID" -- apt-get update -qq
    pct exec "$VMID" -- apt-get install -y --no-install-recommends openssh-server
    pct push "$VMID" "$ROOT_PASSWORD_FILE" /root/.mv-ssh-password -perms 0600
    pct exec "$VMID" -- bash -c 'set -eu; trap "rm -f /root/.mv-ssh-password" EXIT; printf "root:%s\n" "$(cat /root/.mv-ssh-password)" | chpasswd; mkdir -p /etc/ssh/sshd_config.d; printf "PermitRootLogin yes\nPasswordAuthentication yes\n" > /etc/ssh/sshd_config.d/99-media-vision-root.conf; systemctl restart ssh'
fi


for file in install-in-lxc.sh verify_release.py launch-native.sh switch-runtime-user.sh media-vision.service; do
    pct push "$VMID" "${NATIVE_DIR}/${file}" "/root/${file}" -perms 0600
done

# Clean only temporary files staged by THIS installer, on success or failure. Never clean AppData/media.
cleanup_guest_stage() {
    pct exec "$VMID" -- rm -f /root/install-in-lxc.sh /root/verify_release.py /root/launch-native.sh /root/switch-runtime-user.sh /root/media-vision.service || true
}
trap cleanup_guest_stage EXIT

# LXC install script refuses ANY existing AppData / Docker install.
pct exec "$VMID" -- bash /root/install-in-lxc.sh --version "$VERSION" --channel "$CHANNEL" --run-user "$RUN_USER"

lxc_ip="$(pct exec "$VMID" -- hostname -I 2>/dev/null | awk '{print $1}')"
echo "Native Media Vision v${VERSION} HEALTHY on LXC ${VMID} http://${lxc_ip:-<lxc-ip>}:9191"
echo 'Mounts are configured separately via Proxmox; configure LXC-visible paths inside Media Vision.'
