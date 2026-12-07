import React, { useCallback, useState } from 'react';
import Alert from 'Components/Alert';
import Label from 'Components/Label';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import { icons, kinds } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import AddDiscoveredMovieModal from './AddDiscoveredMovieModal';
import {
  MovieDiscoverItem,
  useExcludeDiscoveredMovie,
  useMovieDiscover,
  useRefreshMovieDiscover,
} from './useMovieDiscover';

interface DiscoverRowProps {
  item: MovieDiscoverItem;
  onAdd: (item: MovieDiscoverItem) => void;
  onExclude: (item: MovieDiscoverItem) => void;
  isExcluding: boolean;
}

function DiscoverRow({
  item,
  onAdd,
  onExclude,
  isExcluding,
}: DiscoverRowProps) {
  const handleAdd = useCallback(() => {
    onAdd(item);
  }, [item, onAdd]);

  const handleExclude = useCallback(() => {
    onExclude(item);
  }, [item, onExclude]);

  return (
    <div
      style={{
        alignItems: 'center',
        borderBottom: '1px solid var(--borderColor)',
        display: 'grid',
        gap: '12px',
        gridTemplateColumns: '2fr 80px 2fr 1fr auto',
        padding: '12px 0',
      }}
    >
      <div>
        <strong>{item.title}</strong>
        <div>
          {item.tmdbId > 0
            ? `TMDb ${item.tmdbId}`
            : item.imdbId ?? translate('MovieDiscoverNeedsImdbResolution')}
        </div>
      </div>

      <div>{item.year || '-'}</div>

      <div>{item.lists.join(', ') || '-'}</div>

      <div>
        {item.isExisting ? (
          <Label kind={kinds.SUCCESS}>{translate('Existing')}</Label>
        ) : null}

        {item.isExcluded ? (
          <Label kind={kinds.WARNING}>{translate('Excluded')}</Label>
        ) : null}

        {!item.isExisting && !item.isExcluded ? (
          <Label kind={kinds.INFO}>{translate('Available')}</Label>
        ) : null}
      </div>

      <div style={{ display: 'flex', gap: '8px' }}>
        {item.isExisting && item.existingMovieId ? (
          <Button to={`/movies/${item.existingMovieId}`}>
            {translate('View')}
          </Button>
        ) : null}

        {item.canAdd && !item.isExisting && !item.isExcluded ? (
          <Button kind={kinds.SUCCESS} onPress={handleAdd}>
            {translate('AddMovie')}
          </Button>
        ) : null}

        {!item.isExisting && !item.isExcluded ? (
          <Button
            kind={kinds.WARNING}
            isDisabled={isExcluding}
            onPress={handleExclude}
          >
            {translate('Exclude')}
          </Button>
        ) : null}
      </div>
    </div>
  );
}

function MovieDiscoverPage() {
  const discover = useMovieDiscover();
  const { refreshDiscover, isRefreshing, refreshError } =
    useRefreshMovieDiscover();
  const { excludeDiscoveredMovie, isExcluding } = useExcludeDiscoveredMovie();
  const [selected, setSelected] = useState<MovieDiscoverItem | null>(null);

  const handleRefresh = useCallback(() => {
    refreshDiscover();
  }, [refreshDiscover]);

  const handleAdd = useCallback((item: MovieDiscoverItem) => {
    setSelected(item);
  }, []);

  const handleAddClose = useCallback(() => {
    setSelected(null);
  }, []);

  const handleExclude = useCallback(
    (item: MovieDiscoverItem) => {
      excludeDiscoveredMovie({
        imdbId: item.imdbId,
        tmdbId: item.tmdbId,
        title: item.title,
        year: item.year,
      });
    },
    [excludeDiscoveredMovie]
  );

  return (
    <PageContent title={translate('Discover')}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            label={translate('Refresh')}
            iconName={icons.REFRESH}
            isSpinning={isRefreshing}
            onPress={handleRefresh}
          />
        </PageToolbarSection>
      </PageToolbar>

      <PageContentBody>
        {refreshError ? (
          <Alert kind={kinds.DANGER}>
            Movie discovery refresh failed. See application logs.
          </Alert>
        ) : null}
        {discover.isFetching && !discover.isFetched ? (
          <LoadingIndicator />
        ) : null}

        {!discover.isFetching && discover.error ? (
          <Alert kind={kinds.DANGER}>
            {translate('MovieDiscoverLoadError')}
          </Alert>
        ) : null}

        {discover.isFetched && !discover.error && !discover.data.length ? (
          <Alert kind={kinds.INFO}>{translate('MovieDiscoverNoItems')}</Alert>
        ) : null}

        {discover.data.length ? (
          <div>
            {discover.data.map((item) => (
              <DiscoverRow
                key={
                  item.imdbId ??
                  [
                    'tmdb',
                    String(item.tmdbId),
                    item.title,
                    String(item.year),
                  ].join(':')
                }
                item={item}
                isExcluding={isExcluding}
                onAdd={handleAdd}
                onExclude={handleExclude}
              />
            ))}
          </div>
        ) : null}

        {selected ? (
          <AddDiscoveredMovieModal
            item={selected}
            isOpen={true}
            onModalClose={handleAddClose}
          />
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default MovieDiscoverPage;
