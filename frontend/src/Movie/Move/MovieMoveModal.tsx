import { useQueryClient } from '@tanstack/react-query';
import React, { useCallback, useEffect, useMemo, useState } from 'react';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import Alert from 'Components/Alert';
import FormGroup from 'Components/Form/FormGroup';
import FormLabel from 'Components/Form/FormLabel';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { kinds, sizes } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import { movieApiQueryKey } from 'Movie/movieApi';
import { useMovieRootFolders } from 'Movie/RootFolder/useMovieRootFolders';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';

interface Props {
  movie: Movie;
  isOpen: boolean;
  onModalClose: () => void;
}

function MovieMoveModal({ movie, isOpen, onModalClose }: Props) {
  const queryClient = useQueryClient();
  const executeCommand = useExecuteCommand();
  const { data: rootFolders, isFetching, error } = useMovieRootFolders();
  const [rootFolderId, setRootFolderId] = useState(movie.rootFolderId);
  const isMoving = useCommandExecuting(CommandNames.MoveMovie, {
    movieId: movie.id,
  });

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    const currentRoot = rootFolders.find(
      (rootFolder) => rootFolder.id === movie.rootFolderId
    );

    setRootFolderId(
      currentRoot?.id ??
        rootFolders.find((rootFolder) => rootFolder.accessible)?.id ??
        0
    );
  }, [isOpen, movie.rootFolderId, rootFolders]);

  const rootFolderOptions = useMemo<SelectInputOption[]>(
    () =>
      rootFolders.map((rootFolder) => ({
        key: rootFolder.id,
        value: rootFolder.path,
        disabled: !rootFolder.accessible,
      })),
    [rootFolders]
  );

  const handleRootFolderChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setRootFolderId(Number(value));
    },
    []
  );

  const handleMovePress = useCallback(() => {
    if (!rootFolderId) {
      return;
    }

    executeCommand(
      {
        name: CommandNames.MoveMovie,
        movieId: movie.id,
        destinationRootFolderId: rootFolderId,
      },
      (command) => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/rootfolder'),
        });

        if (command.status === 'completed') {
          onModalClose();
        }
      }
    );
  }, [executeCommand, movie.id, onModalClose, queryClient, rootFolderId]);

  return (
    <Modal
      isOpen={isOpen}
      size={sizes.MEDIUM}
      closeOnBackgroundClick={!isMoving}
      onModalClose={onModalClose}
    >
      <ModalContent showCloseButton={!isMoving} onModalClose={onModalClose}>
        <ModalHeader>
          {translate('MoveFiles')} - {movie.title}
        </ModalHeader>

        <ModalBody>
          {error ? (
            <Alert kind={kinds.DANGER}>
              {translate('MovieRootFoldersLoadError')}
            </Alert>
          ) : null}

          <FormGroup>
            <FormLabel>{translate('Path')}</FormLabel>
            <div>{movie.path}</div>
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('RootFolder')}</FormLabel>
            <SelectInput<string>
              name="rootFolderId"
              value={rootFolderId}
              values={rootFolderOptions}
              isDisabled={isFetching || isMoving}
              onChange={handleRootFolderChange}
            />
          </FormGroup>
        </ModalBody>

        <ModalFooter>
          <Button isDisabled={isMoving} onPress={onModalClose}>
            {translate('Cancel')}
          </Button>

          <SpinnerButton
            kind={kinds.DANGER}
            isSpinning={isMoving}
            isDisabled={!rootFolderId || isFetching || Boolean(error)}
            onPress={handleMovePress}
          >
            {translate('MoveFiles')}
          </SpinnerButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieMoveModal;
