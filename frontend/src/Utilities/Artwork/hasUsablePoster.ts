interface PosterImage {
  coverType: string;
  url?: string | null;
  remoteUrl?: string | null;
}

// A generated proxy URL does not prove that an image exists.
export default function hasUsablePoster(
  id: number,
  images: readonly PosterImage[] | undefined,
  cachedIds: ReadonlySet<number>
): boolean {
  if (cachedIds.has(id)) return true;

  return (images ?? []).some((image) => {
    if (image.coverType !== 'poster') return false;
    const remote = (image.remoteUrl ?? '').trim();
    const local = (image.url ?? '').trim();
    return (
      /^https:\/\/[^/\s]+/i.test(remote) ||
      (local.length > 0 &&
        !local.startsWith('/ArtworkProxy/') &&
        !local.startsWith('ArtworkProxy/') &&
        !local.includes('/ArtworkProxy/'))
    );
  });
}
