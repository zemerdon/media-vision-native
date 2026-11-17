import React, { useCallback, useMemo, useState } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import CommandNames from 'Commands/CommandNames';
import { useExecutingCommands } from 'Commands/useCommands';
import SpinnerButton from 'Components/Link/SpinnerButton';
import PageContentFooter from 'Components/Page/PageContentFooter';
import { kinds } from 'Helpers/Props';
import Movie, { MovieAvailability } from 'Movie/Movie';
import {
  useBulkDeleteMovies,
  useBulkEditMovies,
  useBulkRenameMovies,
} from 'Movie/useMovies';
import styles from 'Series/Index/Select/SeriesIndexSelectFooter.css';
import translate from 'Utilities/String/translate';
import MovieSelectionConfirmModal from './MovieSelectionConfirmModal';
import MovieSelectionEditModal from './MovieSelectionEditModal';
import MovieSelectionMonitoringModal from './MovieSelectionMonitoringModal';
import MovieSelectionMoveModal from './MovieSelectionMoveModal';
import MovieSelectionOrganizeModal from './MovieSelectionOrganizeModal';
import MovieSelectionTagsModal from './MovieSelectionTagsModal';

function MovieIndexSelectFooter() {
  const { selectedCount, useSelectedIds, unselectAll } = useSelect<Movie>();
  const movieIds = useSelectedIds();
  const executingCommands = useExecutingCommands();

  const isMovingMovies = useMemo(() => {
    const selectedMovieIds = new Set(movieIds);

    return executingCommands.some((command) => {
      const body = command.body as { movieId?: number };

      return (
        command.name === CommandNames.MoveMovie &&
        body.movieId != null &&
        selectedMovieIds.has(body.movieId)
      );
    });
  }, [executingCommands, movieIds]);

  const [isEditOpen, setIsEditOpen] = useState(false);
  const [isTagsOpen, setIsTagsOpen] = useState(false);
  const [isMonitoringOpen, setIsMonitoringOpen] = useState(false);
  const [isMoveOpen, setIsMoveOpen] = useState(false);
  const [isRenameOpen, setIsRenameOpen] = useState(false);
  const [deleteMode, setDeleteMode] = useState<'record' | 'files' | null>(null);

  const closeEditModals = useCallback(() => {
    setIsEditOpen(false);
    setIsTagsOpen(false);
    setIsMonitoringOpen(false);
  }, []);

  const closeRename = useCallback(() => {
    setIsRenameOpen(false);
  }, []);

  const closeDelete = useCallback(() => {
    setDeleteMode(null);
  }, []);

  const onDeleteSuccess = useCallback(() => {
    closeDelete();
    unselectAll();
  }, [closeDelete, unselectAll]);

  const onOpenEdit = useCallback(() => {
    setIsEditOpen(true);
  }, []);

  const onCloseEdit = useCallback(() => {
    setIsEditOpen(false);
  }, []);

  const onOpenTags = useCallback(() => {
    setIsTagsOpen(true);
  }, []);

  const onCloseTags = useCallback(() => {
    setIsTagsOpen(false);
  }, []);

  const onOpenMonitoring = useCallback(() => {
    setIsMonitoringOpen(true);
  }, []);

  const onCloseMonitoring = useCallback(() => {
    setIsMonitoringOpen(false);
  }, []);

  const onOpenMove = useCallback(() => {
    setIsMoveOpen(true);
  }, []);

  const onCloseMove = useCallback(() => {
    setIsMoveOpen(false);
  }, []);

  const onOpenRename = useCallback(() => {
    setIsRenameOpen(true);
  }, []);

  const onOpenDeleteRecord = useCallback(() => {
    setDeleteMode('record');
  }, []);

  const onOpenDeleteFiles = useCallback(() => {
    setDeleteMode('files');
  }, []);

  const { editMovies, isEditingMovies } = useBulkEditMovies(closeEditModals);
  const { renameMovies, isRenamingMovies } = useBulkRenameMovies(closeRename);
  const { deleteMovies, isDeletingMovies } =
    useBulkDeleteMovies(onDeleteSuccess);

  const onEditSave = useCallback(
    (payload: {
      monitored?: boolean;
      minimumAvailability?: MovieAvailability;
      qualityProfileId?: number;
    }) => {
      editMovies({ movieIds, ...payload });
    },
    [editMovies, movieIds]
  );

  const onTagsApply = useCallback(
    (tags: number[], applyTags: 'add' | 'remove' | 'replace') => {
      editMovies({ movieIds, tags, applyTags });
    },
    [editMovies, movieIds]
  );

  const onMonitoringSave = useCallback(
    (monitored: boolean) => {
      editMovies({ movieIds, monitored });
    },
    [editMovies, movieIds]
  );

  const onRenameConfirm = useCallback(() => {
    renameMovies({ movieIds });
  }, [movieIds, renameMovies]);

  const onDeleteConfirm = useCallback(() => {
    deleteMovies({
      movieIds,
      deleteFiles: deleteMode === 'files',
    });
  }, [deleteMode, deleteMovies, movieIds]);

  const anySelected = selectedCount > 0;

  return (
    <PageContentFooter className={styles.footer}>
      <div className={styles.buttons}>
        <div className={styles.actionButtons}>
          <SpinnerButton
            isSpinning={isEditingMovies}
            isDisabled={!anySelected}
            onPress={onOpenEdit}
          >
            {translate('Edit')}
          </SpinnerButton>

          <SpinnerButton
            kind={kinds.WARNING}
            isSpinning={isRenamingMovies}
            isDisabled={!anySelected || isMovingMovies}
            onPress={onOpenRename}
          >
            {translate('RenameFiles')}
          </SpinnerButton>

          <SpinnerButton
            kind={kinds.WARNING}
            isSpinning={isMovingMovies}
            isDisabled={!anySelected || isMovingMovies || isRenamingMovies}
            onPress={onOpenMove}
          >
            {translate('MoveFiles')}
          </SpinnerButton>

          <SpinnerButton
            isSpinning={isEditingMovies}
            isDisabled={!anySelected}
            onPress={onOpenTags}
          >
            {translate('SetTags')}
          </SpinnerButton>

          <SpinnerButton
            isSpinning={isEditingMovies}
            isDisabled={!anySelected}
            onPress={onOpenMonitoring}
          >
            {translate('UpdateMonitoring')}
          </SpinnerButton>
        </div>

        <div className={styles.deleteButtons}>
          <SpinnerButton
            kind={kinds.DANGER}
            isSpinning={isDeletingMovies}
            isDisabled={!anySelected}
            onPress={onOpenDeleteRecord}
          >
            {translate('Delete')}
          </SpinnerButton>

          <SpinnerButton
            kind={kinds.DANGER}
            isSpinning={isDeletingMovies}
            isDisabled={!anySelected}
            onPress={onOpenDeleteFiles}
          >
            {translate('DeleteFiles')}
          </SpinnerButton>
        </div>
      </div>

      <div className={styles.selected}>
        {translate('CountMoviesSelected', { count: selectedCount })}
      </div>

      <MovieSelectionEditModal
        isOpen={isEditOpen}
        onSave={onEditSave}
        onModalClose={onCloseEdit}
      />

      <MovieSelectionTagsModal
        isOpen={isTagsOpen}
        onApply={onTagsApply}
        onModalClose={onCloseTags}
      />

      <MovieSelectionMonitoringModal
        isOpen={isMonitoringOpen}
        onSave={onMonitoringSave}
        onModalClose={onCloseMonitoring}
      />

      <MovieSelectionMoveModal
        movieIds={movieIds}
        isOpen={isMoveOpen}
        isMoving={isMovingMovies}
        onModalClose={onCloseMove}
      />

      <MovieSelectionOrganizeModal
        isOpen={isRenameOpen}
        movieIds={movieIds}
        isRenaming={isRenamingMovies}
        onConfirm={onRenameConfirm}
        onModalClose={closeRename}
      />

      <MovieSelectionConfirmModal
        isOpen={deleteMode != null}
        title={
          deleteMode === 'files'
            ? translate('DeleteFiles')
            : translate('Delete')
        }
        message={
          deleteMode === 'files'
            ? `Delete ${selectedCount} selected Movie records and their files? This cannot be undone.`
            : `Delete ${selectedCount} selected Movie records without deleting media files?`
        }
        confirmLabel={
          deleteMode === 'files'
            ? translate('DeleteFiles')
            : translate('Delete')
        }
        danger={true}
        onConfirm={onDeleteConfirm}
        onModalClose={closeDelete}
      />
    </PageContentFooter>
  );
}

export default MovieIndexSelectFooter;
