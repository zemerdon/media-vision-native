import React, { useCallback, useState } from 'react';
import Card from 'Components/Card';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import TagList from 'Components/TagList';
import { icons, kinds } from 'Helpers/Props';
import styles from 'Settings/ImportLists/ImportLists/ImportList.css';
import { useTagList } from 'Tags/useTags';
import formatShortTimeSpan from 'Utilities/Date/formatShortTimeSpan';
import translate from 'Utilities/String/translate';
import EditMovieImportListModal from './EditMovieImportListModal';
import {
  MovieImportListModel,
  useDeleteMovieImportList,
} from './useMovieImportLists';

interface Props extends MovieImportListModel {
  onClonePress: (id: number) => void;
}

function MovieImportListCard({
  id,
  name,
  enabled,
  enableAutomaticAdd,
  searchOnAdd,
  monitored,
  minRefreshInterval,
  tags,
  onClonePress,
}: Props) {
  const tagList = useTagList();
  const { deleteMovieImportList } = useDeleteMovieImportList(id);
  const [isEditOpen, setIsEditOpen] = useState(false);
  const [isDeleteOpen, setIsDeleteOpen] = useState(false);

  const handleEdit = useCallback(() => {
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
    deleteMovieImportList();
    setIsDeleteOpen(false);
  }, [deleteMovieImportList]);

  const handleClonePress = useCallback(() => {
    onClonePress(id);
  }, [id, onClonePress]);

  return (
    <Card
      className={styles.list}
      overlayContent={true}
      aria-label={translate('EditImportListName', { name })}
      onPress={handleEdit}
    >
      <div className={styles.nameContainer}>
        <div className={styles.name}>{name}</div>

        <IconButton
          className={styles.cloneButton}
          title={translate('CloneImportList')}
          aria-label={translate('CloneImportList')}
          name={icons.CLONE}
          onPress={handleClonePress}
        />
      </div>

      <div className={styles.enabled}>
        {enabled ? (
          <Label kind={kinds.SUCCESS}>{translate('Enabled')}</Label>
        ) : (
          <Label kind={kinds.DEFAULT}>{translate('Disabled')}</Label>
        )}

        {enableAutomaticAdd ? (
          <Label kind={kinds.INFO}>{translate('AutomaticAdd')}</Label>
        ) : null}
      </div>

      <div className={styles.enabled}>
        {monitored ? (
          <Label kind={kinds.SUCCESS}>{translate('Monitored')}</Label>
        ) : null}

        {searchOnAdd ? (
          <Label kind={kinds.INFO}>
            {translate('MovieImportListSearchOnAdd')}
          </Label>
        ) : null}
      </div>

      <div className={styles.enabled}>
        <Label kind={kinds.DEFAULT}>
          {translate('Refresh')}: {formatShortTimeSpan(minRefreshInterval)}
        </Label>
      </div>

      <TagList tags={tags} tagList={tagList} />

      <EditMovieImportListModal
        id={id}
        isOpen={isEditOpen}
        onModalClose={handleEditClose}
        onDeletePress={handleDeletePress}
      />

      <ConfirmModal
        isOpen={isDeleteOpen}
        kind={kinds.DANGER}
        title={translate('DeleteImportList')}
        message={translate('DeleteImportListMessageText', { name })}
        confirmLabel={translate('Delete')}
        onConfirm={handleDelete}
        onCancel={handleDeleteClose}
      />
    </Card>
  );
}

export default MovieImportListCard;
