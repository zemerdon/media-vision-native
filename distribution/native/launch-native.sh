#!/bin/sh
# Native service launcher. Never put the metadata credential in a unit file.
set -eu
# Hosted Metadata is an optional integration. Boot the application even
# before the operator has configured the endpoint and its credential.
if [ -s /etc/media-vision/metadata_api_url ] && [ -s /etc/media-vision/metadata_api_key ]; then
    MEDIA_VISION_METADATA_API_URL="$(cat /etc/media-vision/metadata_api_url)"
    MEDIA_VISION_METADATA_API_KEY="$(cat /etc/media-vision/metadata_api_key)"
    if [ -n "$MEDIA_VISION_METADATA_API_URL" ] && [ -n "$MEDIA_VISION_METADATA_API_KEY" ]; then
        export MEDIA_VISION_METADATA_API_URL MEDIA_VISION_METADATA_API_KEY
    else
        unset MEDIA_VISION_METADATA_API_URL MEDIA_VISION_METADATA_API_KEY
        echo 'Hosted Metadata API is not configured; starting Media Vision without it.' >&2
    fi
else
    unset MEDIA_VISION_METADATA_API_URL MEDIA_VISION_METADATA_API_KEY
    echo 'Hosted Metadata API is not configured; starting Media Vision without it.' >&2
fi
exec /opt/media-vision/app/MediaVision -nobrowser -data=/var/lib/media-vision/config
