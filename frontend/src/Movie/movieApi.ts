export const MOVIE_API_ROOT = '/api/v3';

export const movieApiQueryKey = (path: string) =>
  [MOVIE_API_ROOT, path] as const;
