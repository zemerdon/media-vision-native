/* eslint-disable react/jsx-no-bind, no-void -- Explicit row-local discovery actions. */
import React, { useEffect, useRef, useState } from 'react';
import Button from 'Components/Link/Button';
import { sizes } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import fetchJson from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';
import getQueryString from 'Utilities/Fetch/getQueryString';
import styles from './MovieLibraryImportRow.css';

interface DiscoveryPage {
  term: string;
  year?: number | null;
  capped: boolean;
  candidates?: (Movie | null)[] | null;
}

interface DiscoveryResult {
  status: string;
  requests: number;
  plannedQueries: number;
  completedQueries: number;
  pages: DiscoveryPage[];
  corroborated: Movie[];
  evidence: string[];
}

interface Props {
  term: string;
  year?: number;
  onSearchTitle: (title: string) => void;
}

function describe(movie: Movie) {
  return [
    movie.title,
    movie.year > 0 ? String(movie.year) : 'Year unknown',
    movie.runtime > 0 ? `${String(movie.runtime)} min` : 'Runtime unknown',
    `TMDb ${movie.tmdbId}`,
  ].join(' · ');
}

export default function MovieImportDiscoveryPanel({
  term,
  year,
  onSearchTitle,
}: Props) {
  const active = useRef<AbortController | null>(null);
  const [pending, setPending] = useState(false);
  const [message, setMessage] = useState('');
  const [result, setResult] = useState<DiscoveryResult | null>(null);

  useEffect(() => {
    return () => {
      active.current?.abort();
      active.current = null;
    };
  }, []);

  const start = async () => {
    if (active.current) {
      return;
    }

    const controller = new AbortController();
    active.current = controller;
    setPending(true);
    setMessage('');
    setResult(null);

    try {
      const response = await fetchJson<DiscoveryResult, never>({
        path:
          getQueryPath('/movie/lookup/importDiscovery', MOVIE_API_ROOT) +
          getQueryString({ term, year }),
        headers: {
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'MediaVision',
        },
        signal: controller.signal,
      });

      if (active.current === controller) {
        setResult(response);
      }
    } catch {
      if (active.current === controller) {
        setMessage('Discovery request failed. Retry later or search manually.');
      }
    } finally {
      if (active.current === controller) {
        active.current = null;
        setPending(false);
      }
    }
  };

  const cancel = () => {
    active.current?.abort();
    active.current = null;
    setPending(false);
    setMessage('Discovery stopped — partial search, no match selected.');
  };

  const status: Record<string, string> = {
    complete: 'Bounded discovery finished — review only.',
    partial: 'Discovery incomplete — provider lookup failed. Retry later.',
    not_empty: 'Original search now returns results. Retry normal processing.',
    unavailable:
      'Discovery requires TMDb as the enabled primary Movie provider.',
    busy: 'Another Movie discovery is running. Try again when it finishes.',
    cooldown: 'Provider cooldown active. Retry after 30 seconds.',
    invalid: 'This search label is not eligible. Search manually.',
  };

  return (
    <div className={styles.discoveryPanel}>
      <Button
        size={sizes.SMALL}
        isDisabled={pending}
        title="Try up to six alternative title queries without selecting a match"
        onPress={start}
      >
        Find official titles
      </Button>
      {pending ? (
        <>
          <Button size={sizes.SMALL} onPress={cancel}>
            Stop discovery
          </Button>
          <span role="status">Searching alternative titles…</span>
        </>
      ) : null}
      {message ? <span role="status">{message}</span> : null}
      {result ? (
        <>
          <span role="status">
            {status[result.status] ?? 'Discovery incomplete.'}{' '}
            {result.completedQueries}/{result.plannedQueries} alternatives ·{' '}
            {result.requests} requests
          </span>
          {result.corroborated.map((movie) => (
            <Button
              key={movie.tmdbId}
              size={sizes.SMALL}
              title="Search the actual provider title; manual selection is still required"
              onPress={() => onSearchTitle(movie.title)}
            >
              Search official title: {describe(movie)}
            </Button>
          ))}
          {result.pages.length ? (
            <details>
              <summary>
                Search evidence (not verified matches)
                {result.pages.some((page) => page.capped)
                  ? ' — result limit reached'
                  : ''}
              </summary>
              {result.pages.map((page, index) => (
                <div key={index}>
                  <strong>
                    {page.term} {page.year ?? ''} —{' '}
                    {page.candidates?.length ?? 'invalid response'}
                    {page.capped ? ' (capped)' : ''}
                  </strong>
                  {page.candidates?.map((movie, row) => (
                    <div key={row}>
                      {movie ? describe(movie) : 'Invalid provider record'}
                    </div>
                  ))}
                </div>
              ))}
              {result.evidence.map((item) => (
                <div key={item}>{item}</div>
              ))}
            </details>
          ) : null}
        </>
      ) : null}
    </div>
  );
}
