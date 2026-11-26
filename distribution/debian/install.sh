#!/usr/bin/env bash
set -euo pipefail
printf '%s\n' 'The historical Debian downloader/installer has been disabled for safety.' 'It previously downloaded unrelated upstream application binaries and is not a Media Vision installer.' 'Use the locally verified Media Vision application package and the documented upgrade procedure.' >&2
exit 1
