import React, { useCallback } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import IconButton from 'Components/Link/IconButton';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableSelectCell from 'Components/Table/Cells/TableSelectCell';
import TableRow from 'Components/Table/TableRow';
import useModalOpenState from 'Helpers/Hooks/useModalOpenState';
import { icons, kinds } from 'Helpers/Props';
import styles from 'Settings/ImportLists/ImportListExclusions/ImportListExclusionRow.css';
import { SelectStateInputProps } from 'typings/props';
import translate from 'Utilities/String/translate';
import EditMovieImportListExclusionModal from './EditMovieImportListExclusionModal';
import {
  MovieImportListExclusion,
  useDeleteMovieImportListExclusion,
} from './useMovieImportListExclusions';

interface Props extends MovieImportListExclusion {
  onModalClose: () => void;
}

function MovieImportListExclusionRow({
  id,
  imdbId,
  tmdbId,
  title,
  year,
  onModalClose,
}: Props) {
  const { toggleSelected, useIsSelected } =
    useSelect<MovieImportListExclusion>();
  const isSelected = useIsSelected(id);

  const { deleteMovieImportListExclusion } =
    useDeleteMovieImportListExclusion(id);

  const handleSelectedChange = useCallback(
    ({ id, value, shiftKey = false }: SelectStateInputProps) => {
      toggleSelected({
        id,
        isSelected: value,
        shiftKey,
      });
    },
    [toggleSelected]
  );

  const [isEditModalOpen, setEditModalOpen, setEditModalClosed] =
    useModalOpenState(false);

  const handleEditModalClose = useCallback(() => {
    setEditModalClosed();
    onModalClose();
  }, [onModalClose, setEditModalClosed]);

  const [isDeleteModalOpen, setDeleteModalOpen, setDeleteModalClosed] =
    useModalOpenState(false);

  const handleDeletePress = useCallback(() => {
    deleteMovieImportListExclusion();
  }, [deleteMovieImportListExclusion]);

  return (
    <TableRow>
      <TableSelectCell
        id={id}
        isSelected={isSelected}
        onSelectedChange={handleSelectedChange}
      />

      <TableRowCell>{title}</TableRowCell>
      <TableRowCell>{year || '—'}</TableRowCell>
      <TableRowCell>{imdbId}</TableRowCell>

      <TableRowCell className={styles.actions}>
        <IconButton
          name={icons.EDIT}
          aria-label={translate('Edit')}
          onPress={setEditModalOpen}
        />
      </TableRowCell>

      <EditMovieImportListExclusionModal
        id={id}
        imdbId={imdbId}
        tmdbId={tmdbId}
        title={title}
        year={year}
        isOpen={isEditModalOpen}
        onModalClose={handleEditModalClose}
        onDeletePress={setDeleteModalOpen}
      />

      <ConfirmModal
        isOpen={isDeleteModalOpen}
        kind={kinds.DANGER}
        title={translate('DeleteMovieImportListExclusion')}
        message={translate('DeleteMovieImportListExclusionMessageText')}
        confirmLabel={translate('Delete')}
        onConfirm={handleDeletePress}
        onCancel={setDeleteModalClosed}
      />
    </TableRow>
  );
}

export default MovieImportListExclusionRow;
