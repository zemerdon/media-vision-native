export type HeaderSearchManager = 'series' | 'movies' | null;

/**
 * Search operates only on the current, manager-owned media catalogue.
 * It is intentionally hidden on import, activity, settings, statistics,
 * updates, system and metadata discovery pages.
 */
export function getHeaderSearchManager(pathname: string): HeaderSearchManager {
  if (pathname === '/' || pathname.startsWith('/series/')) {
    if (
      pathname === '/' ||
      /^\/series\/(?!settings|activity|wanted|statistics)[^/]+\/?$/.test(
        pathname
      )
    ) {
      return 'series';
    }
  }

  if (
    pathname === '/movies' ||
    /^\/movies\/(?!import|activity|wanted|settings|statistics|collections|discover|add)[^/]+\/?$/.test(
      pathname
    )
  ) {
    return 'movies';
  }

  return null;
}
