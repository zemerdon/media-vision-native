import React, { useCallback, useMemo, useState } from 'react';
import Alert from 'Components/Alert';
import Card from 'Components/Card';
import CheckInput from 'Components/Form/CheckInput';
import Label from 'Components/Label';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import { icons, kinds } from 'Helpers/Props';
import { CheckInputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import EditMovieCollectionModal from './EditMovieCollectionModal';
import ManageMovieCollectionsModal from './ManageMovieCollectionsModal';
import {
  MovieCollectionModel,
  useMovieCollections,
  useRefreshMovieCollections,
} from './useMovieCollections';

interface CollectionCardProps {
  collection: MovieCollectionModel;
  isSelected: boolean;
  onSelectedChange: (id: number, selected: boolean) => void;
}

function CollectionCard({
  collection,
  isSelected,
  onSelectedChange,
}: CollectionCardProps) {
  const [isOpen, setIsOpen] = useState(false);

  const handleOpen = useCallback(() => {
    setIsOpen(true);
  }, []);

  const handleClose = useCallback(() => {
    setIsOpen(false);
  }, []);

  const handleSelectedChange = useCallback(
    ({ value }: CheckInputChanged) => {
      onSelectedChange(collection.id, value);
    },
    [collection.id, onSelectedChange]
  );

  return (
    <>
      <Card
        overlayContent={true}
        aria-label={collection.title}
        title={collection.title}
        onPress={handleOpen}
      >
        <div style={{ display: 'flex', gap: '8px' }}>
          <CheckInput
            name={`collection-${collection.id}`}
            value={isSelected}
            onChange={handleSelectedChange}
          />

          <div>
            <div>
              <strong>{collection.title}</strong>
            </div>

            <div>
              {collection.monitored ? (
                <Label kind={kinds.SUCCESS}>{translate('Monitored')}</Label>
              ) : (
                <Label kind={kinds.DEFAULT}>{translate('Unmonitored')}</Label>
              )}

              {collection.missingMovies ? (
                <Label kind={kinds.WARNING}>
                  {collection.missingMovies} {translate('MissingMovies')}
                </Label>
              ) : null}
            </div>

            <div>
              {collection.movies.length} {translate('Movies')}
            </div>
          </div>
        </div>
      </Card>

      <EditMovieCollectionModal
        collection={collection}
        isOpen={isOpen}
        onModalClose={handleClose}
      />
    </>
  );
}

function MovieCollectionsPage() {
  const collections = useMovieCollections();
  const { refreshCollections, isRefreshing, refreshError } = useRefreshMovieCollections();
  const [selectedIds, setSelectedIds] = useState<Set<number>>(new Set());
  const [isManageOpen, setIsManageOpen] = useState(false);

  const selectedIdList = useMemo(() => Array.from(selectedIds), [selectedIds]);

  const handleRefresh = useCallback(() => {
    refreshCollections();
  }, [refreshCollections]);

  const handleSelectedChange = useCallback((id: number, selected: boolean) => {
    setSelectedIds((current) => {
      const next = new Set(current);

      if (selected) {
        next.add(id);
      } else {
        next.delete(id);
      }

      return next;
    });
  }, []);

  const handleManageOpen = useCallback(() => {
    setIsManageOpen(true);
  }, []);

  const handleManageClose = useCallback(() => {
    setIsManageOpen(false);
  }, []);

  return (
    <PageContent title={translate('Collections')}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            label={translate('Refresh')}
            iconName={icons.REFRESH}
            isSpinning={isRefreshing}
            onPress={handleRefresh}
          />

          <PageToolbarButton
            label={translate('EditSelected')}
            iconName={icons.EDIT}
            isDisabled={!selectedIds.size}
            onPress={handleManageOpen}
          />
        </PageToolbarSection>
      </PageToolbar>

      <PageContentBody>
        {refreshError ? (
          <Alert kind={kinds.DANGER}>
            Movie collection refresh failed. See application logs.
          </Alert>
        ) : null}
        {collections.isFetching && !collections.isFetched ? (
          <LoadingIndicator />
        ) : null}

        {!collections.isFetching && collections.error ? (
          <Alert kind={kinds.DANGER}>
            {translate('MovieCollectionsLoadError')}
          </Alert>
        ) : null}

        {collections.isFetched &&
        !collections.error &&
        !collections.data.length ? (
          <Alert kind={kinds.INFO}>
            {translate('MovieCollectionsNoItems')}
          </Alert>
        ) : null}

        {collections.data.length ? (
          <div
            style={{
              display: 'flex',
              flexWrap: 'wrap',
              gap: '16px',
            }}
          >
            {collections.data.map((collection) => (
              <CollectionCard
                key={collection.id}
                collection={collection}
                isSelected={selectedIds.has(collection.id)}
                onSelectedChange={handleSelectedChange}
              />
            ))}
          </div>
        ) : null}

        <ManageMovieCollectionsModal
          collectionIds={selectedIdList}
          isOpen={isManageOpen}
          onModalClose={handleManageClose}
        />
      </PageContentBody>
    </PageContent>
  );
}

export default MovieCollectionsPage;
