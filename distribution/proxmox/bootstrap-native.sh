#!/usr/bin/env bash
# Versioned GitHub Release bootstrap for native Proxmox LXC.
set -euo pipefail

REPOSITORY=zemerdon/media-vision-native
RELEASE_VERSION="${MEDIA_VISION_RELEASE_VERSION:-1.0.77}"
CHANNEL="${MEDIA_VISION_UPDATE_CHANNEL:-develop}"
RUN_USER="${MEDIA_VISION_RUN_USER:-media-vision}"
[[ "$RELEASE_VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?$ ]] || { echo 'Invalid release version' >&2; exit 64; }
[[ "$RUN_USER" == media-vision || "$RUN_USER" == root ]] || { echo "Invalid runtime user" >&2; exit 64; }
[[ "$CHANNEL" == develop || "$CHANNEL" == stable ]] || { echo 'Invalid release channel' >&2; exit 64; }

die() { echo "ERROR: $*" >&2; exit 1; }
[ "$(id -u)" -eq 0 ] || die 'Run on the Proxmox host as root'
for binary in curl python3 tar sha256sum pct pvesh pvesm pveam; do
    command -v "$binary" >/dev/null || die "Missing Proxmox requirement: $binary"
done

VMID="${MEDIA_VISION_VMID:-$(pvesh get /cluster/nextid | tr -dc '0-9')}"
STORAGE="${MEDIA_VISION_STORAGE:-$(pvesm status --content rootdir | awk 'NR>1 && $3=="active" {print $1;exit}')}"
TEMPLATE_STORAGE="${MEDIA_VISION_TEMPLATE_STORAGE:-$(pvesm status --content vztmpl | awk 'NR>1 && $3=="active" {print $1;exit}')}"
BRIDGE="${MEDIA_VISION_BRIDGE:-vmbr0}"
IP="${MEDIA_VISION_IP:-dhcp}"
GATEWAY="${MEDIA_VISION_GATEWAY:-}"

prompt() {
    local label="$1" default="$2" reply
    [ -r /dev/tty ] || die "${label} required (no interactive console)"
    read -r -p "${label} [${default}]: " reply </dev/tty
    printf '%s' "${reply:-$default}"
}

workdir="$(mktemp -d)"
chmod 0700 "$workdir"
trap 'rm -rf -- "$workdir"' EXIT

if [ "${MEDIA_VISION_UNATTENDED:-0}" != 1 ]; then
    [ -r /dev/tty ] || die 'Interactive console required'
    command -v whiptail >/dev/null 2>&1 ||
        die 'Visual installer requires whiptail (apt install whiptail on Proxmox)'
    # IMPORTANT: match Sonarr/community-scripts Whiptail colour defaults.
    # Custom NEWT_COLORS suppresses active button highlight repaint on TAB
    # in SecureCRT (observed with xterm-256color and reproduced using a PTY).
    unset NEWT_COLORS
    visual() {
        whiptail --backtitle "Media Vision Proxmox Installer" \
            --title "Media Vision Options" "$@" 3>&1 1>&2 2>&3
    }
    visual_storage() {
        local content="$1" selected="$2" title="$3" name type status rest
        local -a options=()
        while read -r name type status rest; do
            [ "$status" = active ] || continue
            options+=("$name" "$type")
        done < <(pvesm status --content "$content" | tail -n +2)
        [ "${#options[@]}" -gt 0 ] || die "No active $content storage"
        visual --default-item "$selected" --menu "$title" 19 76 10 "${options[@]}" || die 'Operator cancelled'
    }
    visual_bridge() {
        local selected="$1" name
        local -a options=()
        while read -r name; do
            [ -n "$name" ] && options+=("$name" "Linux bridge")
        done < <(ip -o link show type bridge 2>/dev/null | awk -F': ' '{sub(/@.*/, "", $2);print $2}')
        if [ "${#options[@]}" -eq 0 ]; then options+=("$selected" "Network bridge"); fi
        visual --default-item "$selected" --menu "Select Proxmox network bridge" 19 76 10 "${options[@]}" || die 'Operator cancelled'
    }
    gateway_from_cidr() {
        local ipv4="${1%%/*}"
        if [[ "$ipv4" =~ ^([0-9]{1,3})\.([0-9]{1,3})\.([0-9]{1,3})\.[0-9]{1,3}$ ]]; then
            printf '%s.%s.%s.1' "${BASH_REMATCH[1]}" "${BASH_REMATCH[2]}" "${BASH_REMATCH[3]}"
        fi
    }
    visual_field() {
        local label="$1" default="$2"
        visual --ok-button "Save" --cancel-button "Back" \
            --inputbox "$label" 12 74 "$default" || die 'Operator cancelled'
    }
    show_defaults() {
        visual --msgbox "Current defaults (including environment overrides):\n\nVMID: $VMID\nRoot storage: $STORAGE\nTemplate storage: $TEMPLATE_STORAGE\nNetwork bridge: $BRIDGE\nIPv4: $IP\n\nNo host media mounts are created by this installer." 19 76
    }
    HOSTNAME="${MEDIA_VISION_HOSTNAME:-media-vision}"
    DISK_GIB="${MEDIA_VISION_DISK_GIB:-16}"
    CORES="${MEDIA_VISION_CORES:-4}"
    MEMORY_MIB="${MEDIA_VISION_MEMORY_MIB:-4096}"
    SWAP_MIB="${MEDIA_VISION_SWAP_MIB:-512}"
    NAMESERVER="${MEDIA_VISION_NAMESERVER:-}"
    TIMEZONE="${MEDIA_VISION_TIMEZONE:-Australia/Brisbane}"
    ROOT_SSH=no
    ROOT_PASSWORD_FILE=""

    visual_timezone() {
        local current="$1" region zone country coord name
        local zonefile=/usr/share/zoneinfo/zone1970.tab
        [ -r "$zonefile" ] || zonefile=/usr/share/zoneinfo/zone.tab
        [ -r "$zonefile" ] || die "Host tzdata listing is missing"
        local -a regions=() cities=()
        while IFS= read -r name; do
            [ -n "$name" ] && regions+=("$name" "Region")
        done < <(awk '!/^#/ && NF>=3 {split($3,x,"/");if(x[2]!="")print x[1]}' "$zonefile" | sort -u)
        region="${current%%/*}"
        region="$(visual --default-item "$region" --menu "Select timezone region: UP/DOWN to choose; TAB moves buttons" 21 76 12 "${regions[@]}")" || die "Cancelled"
        while read -r country coord name; do
            [[ "$name" == "$region/"* ]] || continue
            cities+=("$name" "${name#"$region/"}")
        done < <(awk '!/^#/ && NF>=3 {print $1,$2,$3}' "$zonefile")
        [ "${#cities[@]}" -gt 0 ] || die "No timezones for $region"
        zone="$(visual --default-item "$current" --menu "Select timezone: UP/DOWN choose; TAB buttons; ENTER confirm" 22 76 13 "${cities[@]}")" || die "Cancelled"
        printf "%s" "$zone"
    }
    while :; do
        clear
        printf 'Media Vision Proxmox Installer\n'
        selection="$(visual --notags --ok-button "Select" \
            --cancel-button "Exit Script" \
            --menu "Choose an option:\nUP/DOWN to choose; TAB moves buttons; ENTER confirms; number+ENTER works." \
            21 76 8 \
            "1" "Default Install" \
            "2" "Advanced Install" \
            "3" "User Defaults" \
            "4" "Settings" \
            --default-item "1")" || die 'Operator exited'
        case "$selection" in
            1) MODE=simple; break ;;
            2) MODE=advanced; break ;;
            3)
                show_defaults || die 'Operator cancelled'
                if visual --yesno "Proceed using these user defaults?" 10 63; then
                    MODE=simple
                    break
                fi
                ;;
            4)
                while :; do
                    setting="$(visual --notags --menu "Installer defaults and network settings" 22 76 9 \
                        "1" "LXC VMID" \
                        "2" "Root storage" \
                        "3" "Debian template storage" \
                        "4" "Network bridge" \
                        "5" "IPv4 configuration" \
                        "6" "IPv4 gateway" \
                        "7" "Back to options")" || break
                    case "$setting" in
                        1) VMID="$(visual_field "New unused VMID" "$VMID")" ;;
                        2) STORAGE="$(visual_field "LXC root storage" "$STORAGE")" ;;
                        3) TEMPLATE_STORAGE="$(visual_field "Debian template storage" "$TEMPLATE_STORAGE")" ;;
                        4) BRIDGE="$(visual_field "Network bridge" "$BRIDGE")" ;;
                        5) IP="$(visual_field "IPv4: dhcp or static CIDR" "$IP")" ;;
                        6) GATEWAY="$(visual_field "IPv4 gateway (static only)" "$GATEWAY")" ;;
                        7) break ;;
                    esac
                done
                ;;
        esac
    done
    VMID="$(visual_field "NEW, unused Proxmox LXC VMID" "$VMID")"
    if [ "$MODE" = advanced ]; then
        STORAGE="$(visual_storage rootdir "$STORAGE" "ROOT STORAGE")"
        TEMPLATE_STORAGE="$(visual_storage vztmpl "$TEMPLATE_STORAGE" "TEMPLATE STORAGE")"
        BRIDGE="$(visual_bridge "$BRIDGE")"
        network_mode="$(visual --menu "IPv4 CONFIGURATION" 16 76 4 \
            "dhcp" "Automatic DHCP (recommended)" \
            "static" "Static IP/CIDR and gateway")" || die 'Operator cancelled'
        if [ "$network_mode" = dhcp ]; then
            IP=dhcp
            GATEWAY=""
        else
            if [ "$IP" = dhcp ]; then IP=""; fi
            IP="$(visual_field "Static IPv4/CIDR (example 192.168.1.50/24)" "$IP")"
            [ -n "$GATEWAY" ] || GATEWAY="$(gateway_from_cidr "$IP")"
            GATEWAY="$(visual_field "Static IPv4 gateway" "$GATEWAY")"
        fi
        HOSTNAME="$(visual_field "LXC hostname" "$HOSTNAME")"
        DISK_GIB="$(visual_field "Root disk size in GiB (minimum 16)" "$DISK_GIB")"
        CORES="$(visual_field "CPU cores" "$CORES")"
        MEMORY_MIB="$(visual_field "Memory in MiB" "$MEMORY_MIB")"
        SWAP_MIB="$(visual_field "Swap in MiB" "$SWAP_MIB")"
        NAMESERVER="$(visual_field "DNS server (blank for Proxmox default)" "$NAMESERVER")"
        TIMEZONE="$(visual_timezone "$TIMEZONE")"
        RUN_USER="$(visual --default-item "$RUN_USER" --menu "Media Vision service user (root for root-only LXC mounts)" 16 76 4             media-vision "Dedicated service account (recommended)"             root "Root inside LXC (root-owned bind mounts)")" || die 'Operator cancelled'
        if visual --defaultno --yesno "Enable root SSH with a password in this NEW LXC?\n\nDefault is disabled for security." 13 73; then
            ROOT_SSH=yes
            ssh_password="$(visual --passwordbox "ROOT SSH PASSWORD" 12 74)" || die 'Operator cancelled'
            [ -n "$ssh_password" ] || die 'Root SSH password cannot be empty'
            ssh_confirm="$(visual --passwordbox "CONFIRM ROOT SSH PASSWORD" 12 74)" || die 'Operator cancelled'
            [ "$ssh_password" = "$ssh_confirm" ] || die 'Root SSH passwords do not match'
            unset ssh_confirm
            # Restrict ONLY the secret creation, not Proxmox LXC provisioning.
            # A leaked umask 077 can produce guest /etc mode 0700.
            ( umask 077; printf '%s' "$ssh_password" > "$workdir/root-password" )
            unset ssh_password
            ROOT_PASSWORD_FILE="$workdir/root-password"
        else
            ROOT_SSH=no
        fi
    fi
fi

release_base="https://github.com/${REPOSITORY}/releases/download/v${RELEASE_VERSION}"
curl -fsSL --retry 3 --max-time 60 "$release_base/release-manifest.json" -o "$workdir/release-manifest.json"

# The single Proxmox installer archive is selected from the official
# versioned release manifest and verified before any LXC creation.
python3 - "$workdir/release-manifest.json" "$RELEASE_VERSION" "$CHANNEL" "$workdir/installer.json" <<'PY'
import json, re, sys
from pathlib import Path

manifest = json.loads(Path(sys.argv[1]).read_text())
version, channel = sys.argv[2:4]
release = manifest.get("release") or {}
if manifest.get("schemaVersion") != 1 or manifest.get("product") != "Media Vision" or manifest.get("repository") != "zemerdon/media-vision-native":
    raise SystemExit("invalid native installer manifest identity")
if (release.get("version"), release.get("tag"), release.get("channel")) != (version, "v" + version, channel):
    raise SystemExit("invalid native installer release/channel")
app = [a for a in manifest.get("artifacts", []) if a.get("component") == "app" and a.get("os") == "linux" and a.get("arch") == "x64" and a.get("format") == "tar.gz"]
app_filename = f"media-vision-app-{version}-linux-x64.tar.gz"
app_url = f"https://github.com/zemerdon/media-vision-native/releases/download/v{version}/{app_filename}"
if len(app) != 1 or app[0].get("fileName") != app_filename or app[0].get("url") != app_url or not re.fullmatch("[a-f0-9]{64}", str(app[0].get("sha256", ""))):
    raise SystemExit("release lacks a matching official native Linux app artifact")
items = [a for a in manifest.get("artifacts", []) if a.get("component") == "proxmox-installer" and a.get("runtime") == "native-lxc-x64"]
if len(items) != 1:
    raise SystemExit("native Proxmox installer bundle is not published for this release")
item = items[0]
filename = f"media-vision-native-proxmox-{version}.tar.gz"
expected = f"https://github.com/zemerdon/media-vision-native/releases/download/v{version}/{filename}"
if item.get("url") != expected or item.get("fileName") != filename or item.get("format") != "tar.gz" or not re.fullmatch("[a-f0-9]{64}", str(item.get("sha256", ""))):
    raise SystemExit("invalid native bundle URL/name/SHA256")
if type(item.get("size")) is not int or not (1000 <= item["size"] <= 50 * 1024 * 1024):
    raise SystemExit("invalid native bundle size")
Path(sys.argv[4]).write_text(json.dumps(item))
PY

installer_filename="media-vision-native-proxmox-${RELEASE_VERSION}.tar.gz"
curl -fsSL --retry 3 --max-time 90 "$release_base/$installer_filename" -o "$workdir/$installer_filename"
python3 - "$workdir/$installer_filename" "$workdir/installer.json" "$workdir" <<'PY'
import hashlib, json, pathlib, sys, tarfile

bundle = pathlib.Path(sys.argv[1]); artifact = json.loads(pathlib.Path(sys.argv[2]).read_text())
if bundle.stat().st_size != artifact["size"] or hashlib.sha256(bundle.read_bytes()).hexdigest() != artifact["sha256"]:
    raise SystemExit("native installer bundle SHA256/size mismatch")
with tarfile.open(bundle, "r:gz") as archive:
    members = archive.getmembers()
    paths = [pathlib.PurePosixPath(m.name) for m in members]
    if len(members) > 100 or any(not (m.isfile() or m.isdir()) for m in members):
        raise SystemExit("native bundle contains unsupported members")
    if any(p.is_absolute() or ".." in p.parts or p.parts[0] not in {"proxmox", "native"} for p in paths):
        raise SystemExit("native bundle contains unsafe paths")
    required = {"proxmox/install-native.sh", "native/install-in-lxc.sh", "native/verify_release.py", "native/launch-native.sh", "native/switch-runtime-user.sh", "native/media-vision.service"}
    if not required.issubset({str(p) for p in paths}):
        raise SystemExit("native bundle is incomplete")
    archive.extractall(pathlib.Path(sys.argv[3]) / "stage", filter="data")
PY

args=(--vmid "$VMID" --storage "$STORAGE" --template-storage "$TEMPLATE_STORAGE"
      --bridge "$BRIDGE" --ip "$IP" --version "$RELEASE_VERSION"
      --channel "$CHANNEL" --run-user "$RUN_USER")
if [ "${MEDIA_VISION_UNATTENDED:-0}" != 1 ]; then
    args+=(--hostname "$HOSTNAME" --disk-size "$DISK_GIB" --cores "$CORES"
           --memory "$MEMORY_MIB" --swap "$SWAP_MIB" --timezone "$TIMEZONE"
           --root-ssh "$ROOT_SSH")
    if [ "$ROOT_SSH" = yes ]; then args+=(--root-password-file "$ROOT_PASSWORD_FILE"); fi
    [ -z "$NAMESERVER" ] || args+=(--nameserver "$NAMESERVER")
fi
# Honor explicitly supplied unattended sizing/timezone overrides.
if [ "${MEDIA_VISION_UNATTENDED:-0}" = 1 ]; then
    [ -z "${MEDIA_VISION_HOSTNAME:-}" ] || args+=(--hostname "${MEDIA_VISION_HOSTNAME}")
    [ -z "${MEDIA_VISION_DISK_GIB:-}" ] || args+=(--disk-size "${MEDIA_VISION_DISK_GIB}")
    [ -z "${MEDIA_VISION_CORES:-}" ] || args+=(--cores "${MEDIA_VISION_CORES}")
    [ -z "${MEDIA_VISION_MEMORY_MIB:-}" ] || args+=(--memory "${MEDIA_VISION_MEMORY_MIB}")
    [ -z "${MEDIA_VISION_SWAP_MIB:-}" ] || args+=(--swap "${MEDIA_VISION_SWAP_MIB}")
    [ -z "${MEDIA_VISION_TIMEZONE:-}" ] || args+=(--timezone "${MEDIA_VISION_TIMEZONE}")
    [ -z "${MEDIA_VISION_NAMESERVER:-}" ] || args+=(--nameserver "${MEDIA_VISION_NAMESERVER}")
fi
[ -z "$GATEWAY" ] || args+=(--gateway "$GATEWAY")

echo "Ready to create NEW native LXC $VMID without configuring media mounts."
if [ "${MEDIA_VISION_UNATTENDED:-0}" != 1 ]; then
    visual --ok-button "Create LXC" --cancel-button "Back" --yesno "CONFIRM SETTINGS\n\nVMID: $VMID\nStorage: $STORAGE\nHostname: $HOSTNAME\nCPU: $CORES; RAM: $MEMORY_MIB MiB; Disk: $DISK_GIB GiB\nBridge: $BRIDGE\nIPv4: $IP\nDNS: ${NAMESERVER:-Proxmox default}\nTimezone: $TIMEZONE\nRoot SSH: $ROOT_SSH\nService user: $RUN_USER\n\nNo existing LXC will be overwritten. Media mounts are NOT configured.\n\nCreate this LXC?" 19 76 || die 'Operator cancelled; nothing created'
    clear
    printf '\n  MEDIA VISION  |  Installing native LXC %s\n\n' "$VMID"
fi
bash "$workdir/stage/proxmox/install-native.sh" "${args[@]}"

if [ "${MEDIA_VISION_UNATTENDED:-0}" != 1 ]; then
    lxc_ip="$(pct exec "$VMID" -- hostname -I 2>/dev/null | awk '{print $1}' || true)"
    visual --msgbox "Media Vision installation completed.\n\nLXC VMID: $VMID\nWeb UI: http://${lxc_ip:-<lxc-ip>}:9191\n\nConfigure media mounts separately in Proxmox, then configure Series/Movie root folders in Media Vision.\nMetadata API can be configured later." 15 70
fi
