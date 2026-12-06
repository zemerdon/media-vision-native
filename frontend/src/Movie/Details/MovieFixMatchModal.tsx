import { useQueryClient } from '@tanstack/react-query';
import React, { useEffect, useMemo, useState } from 'react';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import useApiMutation, {
  addOrUpdateQueryClientItem,
} from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { kinds, sizes } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';

interface Props {
  isOpen: boolean;
  movie: Movie;
  onModalClose: () => void;
}

interface MatchRequest {
  expectedImdbId: string;
  verifiedImdbId: string;
  confirm: boolean;
}

export default function MovieFixMatchModal({
  isOpen,
  movie,
  onModalClose,
}: Props) {
  const queryClient = useQueryClient();
  const [term, setTerm] = useState(movie.title);
  const [search, setSearch] = useState('');
  const [selectedId, setSelectedId] = useState('');

  useEffect(() => {
    if (isOpen) {
      setTerm(movie.title);
      setSearch('');
      setSelectedId('');
    }
  }, [isOpen, movie.id]);

  const lookup = useApiQuery<Movie[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/lookup/title',
    queryParams: { term: search, limit: 20 },
    queryOptions: {
      enabled: isOpen && !!search,
      staleTime: 0,
      refetchOnWindowFocus: false,
      retry: false,
    },
  });

  const choices = useMemo(
    () => (lookup.data ?? []).filter((item) => /^tt[0-9]{7,12}$/i.test(item.imdbId)),
    [lookup.data]
  );
  const selected = choices.find((candidate) => candidate.imdbId === selectedId);

  const save = useApiMutation<Movie, MatchRequest>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/' + movie.id + '/fix-match',
    method: 'POST',
    mutationOptions: {
      onSuccess: (updated) => {
        queryClient.setQueryData<Movie[]>(
          movieApiQueryKey('/movie'),
          (previous = []) => addOrUpdateQueryClientItem(previous, updated, 'id')
        );
        queryClient.invalidateQueries({ queryKey: movieApiQueryKey('/movie') });
        onModalClose();
      },
    },
  });

  const searchImdb = () => {
    const query = term.trim();
    if (!query) return;
    setSelectedId('');
    if (search === query) lookup.refetch();
    else setSearch(query);
  };

  return (
    <Modal isOpen={isOpen} size={sizes.LARGE} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>Fix Movie Match</ModalHeader>
        <ModalBody>
          <p>
            Current: <strong>{movie.title} ({movie.year})</strong>
            {' '}· IMDb {movie.imdbId || 'unassigned'}
            {' '}· {movie.metadataSource.toUpperCase()} managed
          </p>
          <p>
            Search the correct Movie title and choose its verified IMDb
            identity. Applying it changes the Movie title, year and metadata
            owner, but retains its original files, paths, monitoring, quality
            profile and legacy TMDB ID.
          </p>
          <label htmlFor="movieFixMatchSearch">Search IMDb Movie</label>
          <div style={{ display: 'flex', gap: '10px', marginTop: '7px' }}>
            <input
              id="movieFixMatchSearch"
              style={{ flex: 1, minWidth: 0 }}
              value={term}
              onChange={(event) => setTerm(event.target.value)}
              onKeyDown={(event) => {
                if (event.key === 'Enter') searchImdb();
              }}
              placeholder="Movie title"
            />
            <Button onPress={searchImdb}>Search IMDb</Button>
          </div>
          {lookup.isFetching ? <p>Searching the configured Movies IMDb index…</p> : null}
          {lookup.error ? (
            <Alert kind={kinds.DANGER}>
              IMDb lookup unavailable. No Movie record was changed.
            </Alert>
          ) : null}
          {search && lookup.isFetched && !lookup.isFetching ? (
            <div style={{ marginTop: 14 }}>
              <label htmlFor="movieFixMatchChoice">Verified Movie candidates</label>
              <select
                id="movieFixMatchChoice"
                style={{ display: 'block', width: '100%', marginTop: 6 }}
                value={selectedId}
                onChange={(event) => setSelectedId(event.target.value)}
              >
                <option value="">Choose the correct IMDb Movie</option>
                {choices.map((candidate) => (
                  <option key={candidate.imdbId} value={candidate.imdbId}>
                    {candidate.title} ({candidate.year || 'year unknown'})
                    {' '}· {candidate.imdbId}
                  </option>
                ))}
              </select>
              {!choices.length ? (
                <p>No verified IMDb candidates. Try an official or alternate title.</p>
              ) : null}
            </div>
          ) : null}
          {selected ? (
            <p>
              Selected: <strong>{selected.title} ({selected.year})</strong>
              {' '}· IMDb {selected.imdbId}
            </p>
          ) : null}
          {save.error ? (
            <Alert kind={kinds.DANGER}>
              {save.error.message || 'Movie identity change was refused.'}
              {' '}No media files or settings were changed.
            </Alert>
          ) : null}
        </ModalBody>
        <ModalFooter>
          <Button onPress={onModalClose}>Cancel</Button>
          <Button
            kind={kinds.PRIMARY}
            isDisabled={!selected || save.isPending}
            onPress={() => {
              if (selected) save.mutate({
                expectedImdbId: movie.imdbId || '',
                verifiedImdbId: selected.imdbId,
                confirm: true,
              });
            }}
          >
            Apply Match
          </Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}
