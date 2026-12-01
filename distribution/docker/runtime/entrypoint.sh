#!/bin/sh
set -eu

PUID="${PUID:-1000}"
PGID="${PGID:-1000}"
UMASK="${UMASK:-002}"

case "$PUID" in
    ''|*[!0-9]*) echo "PUID must be numeric" >&2; exit 64 ;;
esac
case "$PGID" in
    ''|*[!0-9]*) echo "PGID must be numeric" >&2; exit 64 ;;
esac
case "$UMASK" in
    ''|*[!0-7]*) echo "UMASK must be an octal value" >&2; exit 64 ;;
esac

# New deployments use Media Vision names. The old environment keys remain
# accepted solely as upgrade aliases for the same Media Vision metadata API.
MEDIA_VISION_METADATA_API_URL="${MEDIA_VISION_METADATA_API_URL:-${SERIESVISION_METADATA_API_URL:-}}"
MEDIA_VISION_METADATA_API_KEY="${MEDIA_VISION_METADATA_API_KEY:-${SERIESVISION_METADATA_API_KEY:-}}"
MEDIA_VISION_METADATA_API_KEY_FILE="${MEDIA_VISION_METADATA_API_KEY_FILE:-${SERIESVISION_METADATA_API_KEY_FILE:-}}"

if [ -n "$MEDIA_VISION_METADATA_API_KEY_FILE" ]; then
    if [ ! -r "$MEDIA_VISION_METADATA_API_KEY_FILE" ]; then
        echo "Metadata API key file is not readable" >&2
        exit 78
    fi
    MEDIA_VISION_METADATA_API_KEY="$(cat "$MEDIA_VISION_METADATA_API_KEY_FILE")"
fi

if [ -z "$MEDIA_VISION_METADATA_API_URL" ]; then
    echo "MEDIA_VISION_METADATA_API_URL is required for Hosted Metadata mode" >&2
    exit 78
fi
if [ -z "$MEDIA_VISION_METADATA_API_KEY" ]; then
    echo "Metadata API credential is required for Hosted Metadata mode" >&2
    exit 78
fi

export MEDIA_VISION_METADATA_API_URL MEDIA_VISION_METADATA_API_KEY

mkdir -p /config
umask "$UMASK"

if [ "$PUID" = "0" ] || [ "$PGID" = "0" ]; then
    if [ "$PUID" != "0" ] || [ "$PGID" != "0" ]; then
        echo "PUID and PGID must both be 0 when running Media Vision as root" >&2
        exit 64
    fi

    exec /opt/media-vision/MediaVision -nobrowser -data=/config "$@"
fi

current_gid="$(id -g media-vision)"
current_uid="$(id -u media-vision)"
if [ "$current_gid" != "$PGID" ]; then
    groupmod -o -g "$PGID" media-vision
fi
if [ "$current_uid" != "$PUID" ]; then
    usermod -o -u "$PUID" media-vision
fi

chown -R "$PUID:$PGID" /config

exec gosu "$PUID:$PGID" /opt/media-vision/MediaVision -nobrowser -data=/config "$@"
