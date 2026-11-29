import React, { useCallback, useState } from 'react';
import Card from 'Components/Card';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import { kinds } from 'Helpers/Props';
import styles from 'Settings/Tags/Tag.css';
import TagInUse from 'Settings/Tags/TagInUse';
import { useDeleteTag } from 'Tags/useTags';
import translate from 'Utilities/String/translate';
import MovieTagDetailsModal from './MovieTagDetailsModal';
import { useMovieTagDetail } from './useMovieTagDetails';

interface Props {
  id: number;
  label: string;
}

function MovieTagCard({ id, label }: Props) {
  const details = useMovieTagDetail(id);
  const { deleteTag } = useDeleteTag(id);
  const [isDetailsOpen, setIsDetailsOpen] = useState(false);
  const [isDeleteOpen, setIsDeleteOpen] = useState(false);

  const isInUse =
    details.movieIds.length > 0 ||
    details.indexerIds.length > 0 ||
    details.downloadClientIds.length > 0 ||
    details.importListIds.length > 0 ||
    details.notificationIds.length > 0 ||
    details.delayProfileIds.length > 0 ||
    details.releaseProfileIds.length > 0 ||
    details.autoTaggingIds.length > 0;

  const handleDetailsOpen = useCallback(() => {
    setIsDetailsOpen(true);
  }, []);

  const handleDetailsClose = useCallback(() => {
    setIsDetailsOpen(false);
  }, []);

  const handleDeletePress = useCallback(() => {
    setIsDetailsOpen(false);
    setIsDeleteOpen(true);
  }, []);

  const handleDeleteClose = useCallback(() => {
    setIsDeleteOpen(false);
  }, []);

  const handleDelete = useCallback(() => {
    deleteTag();
    setIsDeleteOpen(false);
  }, [deleteTag]);

  return (
    <Card
      className={styles.tag}
      overlayContent={true}
      aria-label={translate('TagDetails', { label })}
      onPress={handleDetailsOpen}
    >
      <div className={styles.label}>{label}</div>

      {isInUse ? (
        <div>
          <TagInUse
            label={translate('Movies')}
            count={details.movieIds.length}
          />
          <TagInUse
            label={translate('Indexer')}
            labelPlural={translate('Indexers')}
            count={details.indexerIds.length}
          />
          <TagInUse
            label={translate('DownloadClient')}
            labelPlural={translate('DownloadClients')}
            count={details.downloadClientIds.length}
          />
          <TagInUse
            label={translate('ImportList')}
            labelPlural={translate('ImportLists')}
            count={details.importListIds.length}
          />
          <TagInUse
            label={translate('Connection')}
            labelPlural={translate('Connections')}
            count={details.notificationIds.length}
          />
          <TagInUse
            label={translate('DelayProfile')}
            labelPlural={translate('DelayProfiles')}
            count={details.delayProfileIds.length}
          />
          <TagInUse
            label={translate('ReleaseProfile')}
            labelPlural={translate('ReleaseProfiles')}
            count={details.releaseProfileIds.length}
          />
          <TagInUse
            label={translate('AutoTagging')}
            count={details.autoTaggingIds.length}
          />
        </div>
      ) : (
        <div>{translate('NoLinks')}</div>
      )}

      <MovieTagDetailsModal
        id={id}
        label={label}
        isOpen={isDetailsOpen}
        onModalClose={handleDetailsClose}
        onDeletePress={handleDeletePress}
      />

      <ConfirmModal
        isOpen={isDeleteOpen}
        kind={kinds.DANGER}
        title={translate('DeleteTag')}
        message={translate('DeleteTagMessageText', { label })}
        confirmLabel={translate('Delete')}
        onConfirm={handleDelete}
        onCancel={handleDeleteClose}
      />
    </Card>
  );
}

export default MovieTagCard;
