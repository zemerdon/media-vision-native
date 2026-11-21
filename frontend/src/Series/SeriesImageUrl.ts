import type { CoverType, Image } from './Series';

// Series keeps its own cached artwork path. If the cache is absent, the
// metadata source's HTTPS artwork URL is a display-only fallback.
export function getSeriesImageFallbackUrl(
  image: Image | null,
  attemptedUrl: string | null
): string | null {
  const remoteUrl = image?.remoteUrl;

  if (
    !remoteUrl ||
    !/^https:\/\/[^/\s?#]+/i.test(remoteUrl) ||
    remoteUrl === attemptedUrl
  ) {
    return null;
  }

  return remoteUrl;
}

export function getSeriesImageUrl(
  image: Image,
  coverType: CoverType,
  size: number
): string | null {
  const localUrl = image?.url;

  return localUrl
    ? localUrl.replace(`${coverType}.jpg`, `${coverType}-${size}.jpg`)
    : getSeriesImageFallbackUrl(image, null);
}
