FROM debian:trixie-slim

ARG VERSION=dev
ARG VCS_REF=unknown
ARG BUILD_DATE=unknown

LABEL org.opencontainers.image.title="Media Vision" \
      org.opencontainers.image.description="Media Vision hosted-metadata runtime" \
      org.opencontainers.image.source="https://github.com/zemerdon/media-vision" \
      org.opencontainers.image.version="${VERSION}" \
      org.opencontainers.image.revision="${VCS_REF}" \
      org.opencontainers.image.created="${BUILD_DATE}"

ENV DEBIAN_FRONTEND=noninteractive \
    PUID=1000 \
    PGID=1000 \
    UMASK=002 \
    TZ=Etc/UTC \
    MEDIA_VISION_CONTAINER=1 \
    MEDIA_VISION_HEALTH_URL=http://127.0.0.1:9191/ping

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl gosu libicu76 tzdata \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd --gid 1000 media-vision \
    && useradd --uid 1000 --gid 1000 --home-dir /config --shell /usr/sbin/nologin media-vision

WORKDIR /opt/media-vision

COPY app.tar.gz /tmp/media-vision-app.tar.gz
RUN mkdir -p /tmp/media-vision-extract \
    && tar -xzf /tmp/media-vision-app.tar.gz -C /tmp/media-vision-extract \
    && test -x /tmp/media-vision-extract/MediaVision/MediaVision \
    && test -x /tmp/media-vision-extract/MediaVision/MediaVision.Update/MediaVision.Update \
    && cp -a /tmp/media-vision-extract/MediaVision/. /opt/media-vision/ \
    && rm -rf /tmp/media-vision-app.tar.gz /tmp/media-vision-extract \
    && chmod -R a+rX /opt/media-vision

COPY entrypoint.sh /usr/local/bin/media-vision-entrypoint
RUN chmod 0755 /usr/local/bin/media-vision-entrypoint

VOLUME ["/config"]
EXPOSE 9191

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=5 \
    CMD curl -fsS "$MEDIA_VISION_HEALTH_URL" >/dev/null || exit 1

ENTRYPOINT ["/usr/local/bin/media-vision-entrypoint"]
