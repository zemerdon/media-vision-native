#!/usr/bin/env bash
# Explicit operator-only runtime identity switch for native Media Vision.
# Does NOT modify library mounts, media files, or ownership.
set -euo pipefail

SERVICE=/etc/systemd/system/media-vision.service
DROPIN_DIR=/etc/systemd/system/media-vision.service.d
DROPIN=$DROPIN_DIR/10-runtime-user.conf
CONFIG_DIR=/var/lib/media-vision/config
RUN_USER=""
RESTART=no

die() { printf 'ERROR: %s\n' "$*" >&2; exit 1; }
usage() {
    echo 'Usage: switch-runtime-user.sh --user root|media-vision|EXISTING_ACCOUNT [--restart]'
    echo 'A privileged operator must choose the user. No media mounts are changed.'
    echo 'Without --restart, changes take effect on the next service restart.'
}

while [ "$#" -gt 0 ]; do
    case "$1" in
        --user) [ "$#" -ge 2 ] || die 'Missing user'; RUN_USER="$2"; shift 2 ;;
        --restart) RESTART=yes; shift ;;
        -h|--help) usage; exit 0 ;;
        *) die "Unknown option: $1" ;;
    esac
done

[ "$(id -u)" -eq 0 ] || die 'Run as root inside the Media Vision LXC'
[[ "$RUN_USER" =~ ^[a-z_][a-z0-9_-]{0,30}$ ]] || die 'Invalid Unix username'
getent passwd "$RUN_USER" >/dev/null || die "User $RUN_USER does not exist inside this LXC"
RUN_GROUP="$(id -gn "$RUN_USER")"
[[ "$RUN_GROUP" =~ ^[a-z_][a-z0-9_-]{0,30}$ ]] || die 'Invalid Unix primary group'
[ -f "$SERVICE" ] || die 'Native media-vision.service is not installed'
[ -d "$CONFIG_DIR" ] || die 'Native Media Vision AppData directory is missing'

if [ "$RUN_USER" != root ]; then
    runuser -u "$RUN_USER" -- test -r "$CONFIG_DIR/config.xml" ||
        die "$RUN_USER cannot read Media Vision configuration"
    runuser -u "$RUN_USER" -- test -w "$CONFIG_DIR" ||
        die "$RUN_USER cannot write Media Vision AppData. Fix ONLY private AppData permissions first; never chown media mounts."
    for path in /etc/media-vision/metadata_api_url /etc/media-vision/metadata_api_key; do
        if [ -s "$path" ]; then
            runuser -u "$RUN_USER" -- test -r "$path" ||
                die "$RUN_USER cannot read private API configuration $path"
        fi
    done
fi

install -d -m 0755 "$DROPIN_DIR"
tmp="$(mktemp "$DROPIN_DIR/.runtime-user.XXXXXX")"
backup="$(mktemp "$DROPIN_DIR/.runtime-backup.XXXXXX")"
trap 'rm -f -- "$tmp" "$backup"' EXIT
had_previous=no
if [ -e "$DROPIN" ]; then
    [ ! -L "$DROPIN" ] && [ -f "$DROPIN" ] || die "Unsafe existing runtime override"
    cp -p -- "$DROPIN" "$backup"
    had_previous=yes
fi
printf '[Service]\nUser=%s\nGroup=%s\n' "$RUN_USER" "$RUN_GROUP" > "$tmp"
chmod 0644 "$tmp"
mv -f -- "$tmp" "$DROPIN"
systemctl daemon-reload
printf 'Media Vision runtime identity configured: %s:%s.\n' "$RUN_USER" "$RUN_GROUP"
if [ "$RESTART" = yes ]; then
    if ! systemctl restart media-vision.service || ! systemctl is-active --quiet media-vision.service; then
        echo 'Restart failed; restoring previous runtime identity...' >&2
        if [ "$had_previous" = yes ]; then
            mv -f -- "$backup" "$DROPIN"
        else
            rm -f -- "$DROPIN"
        fi
        systemctl daemon-reload || true
        systemctl restart media-vision.service || true
        die 'Runtime user switch failed and override was restored. Inspect journalctl -u media-vision.service.'
    fi
    echo 'Media Vision restarted. Verify WebUI and mounted-folder access.'
else
    echo 'Restart with: systemctl restart media-vision.service'
fi
