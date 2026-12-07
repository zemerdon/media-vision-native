import React, { useCallback } from 'react';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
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
import { kinds, sizes } from 'Helpers/Props';
import {
  useMovieRenamePreview,
  useRenameMovieFiles,
} from 'Movie/Files/useMovieFileActions';
import Movie from 'Movie/Movie';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';

const columns: Column[] = [
  {
    name: 'existingPath',
    label: () => translate('ExistingPath'),
    isVisible: true,
  },
  {
    name: 'newPath',
    label: () => translate('NewPath'),
    isVisible: true,
  },
];

interface MovieRenameModalProps {
  movie: Movie | null;
  isOpen: boolean;
  onModalClose: () => void;
}

function MovieRenameModal({
  movie,
  isOpen,
  onModalClose,
}: MovieRenameModalProps) {
  const movieId = movie?.id ?? 0;
  const {
    data: previews,
    isFetching,
    error: previewError,
  } = useMovieRenamePreview(movieId, isOpen);

  const { renameMovieFiles, isRenaming, renameError } = useRenameMovieFiles(
    movieId,
    onModalClose
  );

  const handleRenamePress = useCallback(() => {
    if (!movie || previews.length === 0) {
      return;
    }

    renameMovieFiles({
      movieFileIds: previews.map((preview) => preview.movieFileId),
    });
  }, [movie, previews, renameMovieFiles]);

  return (
    <Modal isOpen={isOpen} size={sizes.EXTRA_LARGE} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {translate('MovieRenameFilesTitle', {
            title: movie?.title ?? '',
          })}
        </ModalHeader>

        <ModalBody>
          <Alert kind={kinds.INFO}>
            {translate('MovieRenamePreviewHelpText')}
          </Alert>

          {movie?.path ? (
            <Alert>
              {translate('MovieRenamePath', {
                path: movie.path,
              })}
            </Alert>
          ) : null}

          {isFetching ? <LoadingIndicator /> : null}

          {!isFetching && previewError ? (
            <Alert kind={kinds.DANGER}>
              {getErrorMessage(previewError) ||
                translate('MovieRenamePreviewLoadError')}
            </Alert>
          ) : null}

          {renameError ? (
            <Alert kind={kinds.DANGER}>
              {getErrorMessage(renameError) || translate('MovieRenameFailed')}
            </Alert>
          ) : null}

          {!isFetching && !previewError && previews.length === 0 ? (
            <Alert kind={kinds.INFO}>{translate('MovieRenameNoChanges')}</Alert>
          ) : null}

          {!isFetching && !previewError && previews.length > 0 ? (
            <Table columns={columns}>
              <TableBody>
                {previews.map((preview) => (
                  <TableRow key={preview.movieFileId}>
                    <TableRowCell>{preview.existingPath}</TableRowCell>
                    <TableRowCell>{preview.newPath}</TableRowCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          ) : null}
        </ModalBody>

        <ModalFooter>
          <Button onPress={onModalClose}>{translate('Cancel')}</Button>
          <SpinnerButton
            kind={kinds.PRIMARY}
            isDisabled={isFetching || !!previewError || previews.length === 0}
            isSpinning={isRenaming}
            onPress={handleRenamePress}
          >
            {translate('RenameFiles')}
          </SpinnerButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieRenameModal;
