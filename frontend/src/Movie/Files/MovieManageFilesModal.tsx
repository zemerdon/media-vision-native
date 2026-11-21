import React, { useCallback, useMemo, useState } from 'react';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import IconButton from 'Components/Link/IconButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import { icons, kinds, sizes } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import MovieFileEditionModal from './MovieFileEditionModal';
import MovieFileReleaseGroupModal from './MovieFileReleaseGroupModal';
import {
  MovieFile,
  useDeleteMovieFile,
  useMovieFiles,
} from './useMovieFileActions';

const columns: Column[] = [
  { name: 'path', label: () => translate('Path'), isVisible: true },
  { name: 'quality', label: () => translate('Quality'), isVisible: true },
  { name: 'edition', label: () => translate('Edition'), isVisible: true },
  {
    name: 'releaseGroup',
    label: () => translate('ReleaseGroup'),
    isVisible: true,
  },
  { name: 'size', label: () => translate('Size'), isVisible: true },
  { name: 'dateAdded', label: () => translate('DateAdded'), isVisible: true },
  { name: 'actions', label: '', isVisible: true, isModifiable: 'disabled' },
];

interface RowProps {
  file: MovieFile;
  onEditEditionPress: (file: MovieFile) => void;
  onEditReleaseGroupPress: (file: MovieFile) => void;
  onDeletePress: (file: MovieFile) => void;
}

function MovieManageFileRow({
  file,
  onEditEditionPress,
  onEditReleaseGroupPress,
  onDeletePress,
}: RowProps) {
  const handleEditEditionPress = useCallback(() => {
    onEditEditionPress(file);
  }, [file, onEditEditionPress]);

  const handleEditReleaseGroupPress = useCallback(() => {
    onEditReleaseGroupPress(file);
  }, [file, onEditReleaseGroupPress]);

  const handleDeletePress = useCallback(() => {
    onDeletePress(file);
  }, [file, onDeletePress]);

  return (
    <TableRow>
      <TableRowCell>{file.relativePath}</TableRowCell>
      <TableRowCell>{file.quality?.quality?.name ?? '-'}</TableRowCell>
      <TableRowCell>{file.edition || '-'}</TableRowCell>
      <TableRowCell>{file.releaseGroup || '-'}</TableRowCell>
      <TableRowCell>{formatBytes(file.size)}</TableRowCell>
      <TableRowCell>
        {file.dateAdded ? new Date(file.dateAdded).toLocaleString() : '-'}
      </TableRowCell>
      <TableRowCell>
        <IconButton
          name={icons.EDIT}
          title={translate('Edition')}
          aria-label={translate('Edition')}
          onPress={handleEditEditionPress}
        />
        <IconButton
          name={icons.EDIT}
          title={translate('ReleaseGroup')}
          aria-label={translate('ReleaseGroup')}
          onPress={handleEditReleaseGroupPress}
        />
        <IconButton
          name={icons.DELETE}
          kind={kinds.DANGER}
          title={translate('Delete')}
          aria-label={translate('Delete')}
          onPress={handleDeletePress}
        />
      </TableRowCell>
    </TableRow>
  );
}

interface Props {
  movie: Movie;
  isOpen: boolean;
  onModalClose: () => void;
}

function MovieManageFilesModal({ movie, isOpen, onModalClose }: Props) {
  const {
    data: movieFiles,
    isFetching,
    isFetched,
    error,
  } = useMovieFiles(movie.id);
  const [editFileId, setEditFileId] = useState<number | null>(null);
  const [editReleaseGroupFileId, setEditReleaseGroupFileId] = useState<
    number | null
  >(null);
  const [deleteFileId, setDeleteFileId] = useState<number | null>(null);
  const editFile = useMemo(
    () => movieFiles.find((file) => file.id === editFileId) ?? null,
    [editFileId, movieFiles]
  );
  const editReleaseGroupFile = useMemo(
    () => movieFiles.find((file) => file.id === editReleaseGroupFileId) ?? null,
    [editReleaseGroupFileId, movieFiles]
  );
  const deleteFile = useMemo(
    () => movieFiles.find((file) => file.id === deleteFileId) ?? null,
    [deleteFileId, movieFiles]
  );
  const { deleteMovieFile, isDeletingMovieFile, deleteMovieFileError } =
    useDeleteMovieFile(deleteFileId ?? 0, () => {
      setDeleteFileId(null);
    });

  const handleEditEditionPress = useCallback((file: MovieFile) => {
    setEditFileId(file.id);
  }, []);

  const handleEditEditionClose = useCallback(() => {
    setEditFileId(null);
  }, []);

  const handleEditReleaseGroupPress = useCallback((file: MovieFile) => {
    setEditReleaseGroupFileId(file.id);
  }, []);

  const handleEditReleaseGroupClose = useCallback(() => {
    setEditReleaseGroupFileId(null);
  }, []);

  const handleDeletePress = useCallback((file: MovieFile) => {
    setDeleteFileId(file.id);
  }, []);

  const handleDeleteConfirm = useCallback(() => {
    if (deleteFileId) {
      deleteMovieFile();
    }
  }, [deleteFileId, deleteMovieFile]);

  const handleDeleteCancel = useCallback(() => {
    if (!isDeletingMovieFile) {
      setDeleteFileId(null);
    }
  }, [isDeletingMovieFile]);

  const handleClose = useCallback(() => {
    if (!isDeletingMovieFile) {
      setEditFileId(null);
      setEditReleaseGroupFileId(null);
      setDeleteFileId(null);
      onModalClose();
    }
  }, [isDeletingMovieFile, onModalClose]);

  return (
    <Modal
      isOpen={isOpen}
      size={sizes.EXTRA_LARGE}
      closeOnBackgroundClick={!isDeletingMovieFile}
      onModalClose={handleClose}
    >
      <ModalContent onModalClose={handleClose}>
        <ModalHeader>{translate('ManageFiles')}</ModalHeader>

        <ModalBody>
          {isFetching && !isFetched ? <LoadingIndicator /> : null}

          {!isFetching && error ? (
            <Alert kind={kinds.DANGER}>{translate('MovieLoadError')}</Alert>
          ) : null}

          {deleteMovieFileError ? (
            <Alert kind={kinds.DANGER}>{deleteMovieFileError.message}</Alert>
          ) : null}

          {isFetched && !error && !movieFiles.length ? (
            <Alert kind={kinds.INFO}>{translate('NoMovieFiles')}</Alert>
          ) : null}

          {movieFiles.length ? (
            <Table columns={columns}>
              <TableBody>
                {movieFiles.map((file) => (
                  <MovieManageFileRow
                    key={file.id}
                    file={file}
                    onEditEditionPress={handleEditEditionPress}
                    onEditReleaseGroupPress={handleEditReleaseGroupPress}
                    onDeletePress={handleDeletePress}
                  />
                ))}
              </TableBody>
            </Table>
          ) : null}
        </ModalBody>

        <ModalFooter>
          <Button isDisabled={isDeletingMovieFile} onPress={handleClose}>
            {translate('Close')}
          </Button>
        </ModalFooter>
      </ModalContent>

      {editFile ? (
        <MovieFileEditionModal
          file={editFile}
          isOpen={true}
          onModalClose={handleEditEditionClose}
        />
      ) : null}

      {editReleaseGroupFile ? (
        <MovieFileReleaseGroupModal
          file={editReleaseGroupFile}
          isOpen={true}
          onModalClose={handleEditReleaseGroupClose}
        />
      ) : null}

      <ConfirmModal
        isOpen={deleteFile !== null}
        kind={kinds.DANGER}
        title={translate('Delete')}
        message={translate('DeleteEpisodeFileMessage', {
          path: deleteFile?.relativePath ?? '',
        })}
        confirmLabel={translate('Delete')}
        cancelLabel={translate('Cancel')}
        isSpinning={isDeletingMovieFile}
        onConfirm={handleDeleteConfirm}
        onCancel={handleDeleteCancel}
      />
    </Modal>
  );
}

export default MovieManageFilesModal;
