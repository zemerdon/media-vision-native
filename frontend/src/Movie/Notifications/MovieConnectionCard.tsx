import React, { useCallback, useState } from 'react';
import Card from 'Components/Card';
import Label from 'Components/Label';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import TagList from 'Components/TagList';
import { kinds } from 'Helpers/Props';
import styles from 'Settings/Notifications/Notifications/Notification.css';
import { useTagList } from 'Tags/useTags';
import translate from 'Utilities/String/translate';
import EditMovieConnectionModal from './EditMovieConnectionModal';
import {
  MovieNotificationModel,
  useDeleteMovieConnection,
} from './useMovieConnections';

function MovieConnectionCard({
  id,
  name,
  onGrab,
  onDownload,
  onUpgrade,
  onRename,
  onMovieAdded,
  onMovieDelete,
  onMovieFileDelete,
  onMovieFileDeleteForUpgrade,
  onHealthIssue,
  onHealthRestored,
  onApplicationUpdate,
  supportsOnGrab,
  supportsOnDownload,
  supportsOnUpgrade,
  supportsOnRename,
  supportsOnMovieAdded,
  supportsOnMovieDelete,
  supportsOnMovieFileDelete,
  supportsOnMovieFileDeleteForUpgrade,
  supportsOnHealthIssue,
  supportsOnHealthRestored,
  supportsOnApplicationUpdate,
  tags,
}: MovieNotificationModel) {
  const tagList = useTagList();
  const { deleteMovieConnection } = useDeleteMovieConnection(id);
  const [isEditOpen, setIsEditOpen] = useState(false);
  const [isDeleteOpen, setIsDeleteOpen] = useState(false);

  const handleEditPress = useCallback(() => {
    setIsEditOpen(true);
  }, []);

  const handleEditClose = useCallback(() => {
    setIsEditOpen(false);
  }, []);

  const handleDeletePress = useCallback(() => {
    setIsEditOpen(false);
    setIsDeleteOpen(true);
  }, []);

  const handleDeleteClose = useCallback(() => {
    setIsDeleteOpen(false);
  }, []);

  const handleDelete = useCallback(() => {
    deleteMovieConnection();
    setIsDeleteOpen(false);
  }, [deleteMovieConnection]);

  const hasEvent =
    onGrab ||
    onDownload ||
    onRename ||
    onMovieAdded ||
    onMovieDelete ||
    onMovieFileDelete ||
    onHealthIssue ||
    onHealthRestored ||
    onApplicationUpdate;

  return (
    <Card
      className={styles.notification}
      overlayContent={true}
      aria-label={translate('EditConnectionName', { name })}
      onPress={handleEditPress}
    >
      <div className={styles.name}>{name}</div>

      {supportsOnGrab && onGrab ? (
        <Label kind={kinds.SUCCESS}>{translate('OnGrab')}</Label>
      ) : null}

      {supportsOnDownload && onDownload ? (
        <Label kind={kinds.SUCCESS}>{translate('OnFileImport')}</Label>
      ) : null}

      {supportsOnUpgrade && onDownload && onUpgrade ? (
        <Label kind={kinds.SUCCESS}>{translate('OnFileUpgrade')}</Label>
      ) : null}

      {supportsOnRename && onRename ? (
        <Label kind={kinds.SUCCESS}>{translate('OnRename')}</Label>
      ) : null}

      {supportsOnMovieAdded && onMovieAdded ? (
        <Label kind={kinds.SUCCESS}>{translate('OnMovieAdded')}</Label>
      ) : null}

      {supportsOnMovieDelete && onMovieDelete ? (
        <Label kind={kinds.SUCCESS}>{translate('OnMovieDelete')}</Label>
      ) : null}

      {supportsOnMovieFileDelete && onMovieFileDelete ? (
        <Label kind={kinds.SUCCESS}>{translate('OnMovieFileDelete')}</Label>
      ) : null}

      {supportsOnMovieFileDeleteForUpgrade &&
      onMovieFileDelete &&
      onMovieFileDeleteForUpgrade ? (
        <Label kind={kinds.SUCCESS}>
          {translate('OnMovieFileDeleteForUpgrade')}
        </Label>
      ) : null}

      {supportsOnHealthIssue && onHealthIssue ? (
        <Label kind={kinds.SUCCESS}>{translate('OnHealthIssue')}</Label>
      ) : null}

      {supportsOnHealthRestored && onHealthRestored ? (
        <Label kind={kinds.SUCCESS}>{translate('OnHealthRestored')}</Label>
      ) : null}

      {supportsOnApplicationUpdate && onApplicationUpdate ? (
        <Label kind={kinds.SUCCESS}>{translate('OnApplicationUpdate')}</Label>
      ) : null}

      {hasEvent ? null : (
        <Label kind={kinds.DISABLED} outline={true}>
          {translate('Disabled')}
        </Label>
      )}

      <TagList tags={tags} tagList={tagList} />

      <EditMovieConnectionModal
        id={id}
        isOpen={isEditOpen}
        onModalClose={handleEditClose}
        onDeletePress={handleDeletePress}
      />

      <ConfirmModal
        isOpen={isDeleteOpen}
        kind={kinds.DANGER}
        title={translate('DeleteNotification')}
        message={translate('DeleteNotificationMessageText', { name })}
        confirmLabel={translate('Delete')}
        onConfirm={handleDelete}
        onCancel={handleDeleteClose}
      />
    </Card>
  );
}

export default MovieConnectionCard;
