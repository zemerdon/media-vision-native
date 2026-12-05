import React, { useCallback, useEffect, useMemo, useState } from 'react';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import Alert from 'Components/Alert';
import CheckInput from 'Components/Form/CheckInput';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import TextInput from 'Components/Form/TextInput';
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
import { inputTypes, kinds, sizes } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import { QualityModel } from 'Quality/Quality';
import { CheckInputChanged, InputChanged } from 'typings/inputs';
import formatBytes from 'Utilities/Number/formatBytes';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import {
  MovieManualImportItem,
  useInvalidateMovieManualImport,
  useMovieManualImport,
  useMovieManualImportQualityDefinitions,
  useReprocessMovieManualImport,
} from './useMovieManualImport';

type MovieImportMode = 'auto' | 'move' | 'copy';

function getColumns(showMovie: boolean): Column[] {
  return [
    { name: 'select', label: '', isVisible: true, isModifiable: 'disabled' },
    { name: 'path', label: () => translate('Path'), isVisible: true },
    ...(showMovie
      ? [{ name: 'movie', label: () => translate('Movie'), isVisible: true }]
      : []),
    { name: 'quality', label: () => translate('Quality'), isVisible: true },
    { name: 'edition', label: () => translate('Edition'), isVisible: true },
    {
      name: 'releaseGroup',
      label: () => translate('ReleaseGroup'),
      isVisible: true,
    },
    { name: 'size', label: () => translate('Size'), isVisible: true },
    {
      name: 'customFormats',
      label: () => translate('CustomFormatScore'),
      isVisible: true,
    },
    {
      name: 'rejections',
      label: () => translate('Rejections'),
      isVisible: true,
    },
  ];
}

const importModeOptions: SelectInputOption[] = [
  { key: 'auto', value: () => translate('Automatic') },
  { key: 'move', value: () => translate('MoveFiles') },
  { key: 'copy', value: () => translate('CopyFiles') },
];

interface Props {
  movie?: Movie;
  isOpen: boolean;
  onModalClose: () => void;
}

interface RowProps {
  item: MovieManualImportItem;
  isSelected: boolean;
  showMovie: boolean;
  isSelectionDisabled: boolean;
  qualityOptions: SelectInputOption[];
  isReprocessing: boolean;
  onSelectedChange: (
    item: MovieManualImportItem,
    change: CheckInputChanged
  ) => void;
  onQualityChange: (
    item: MovieManualImportItem,
    change: InputChanged<string>
  ) => void;
  onEditionChange: (
    item: MovieManualImportItem,
    change: InputChanged<string>
  ) => void;
  onEditionBlur: (path: string) => void;
  onReleaseGroupChange: (
    item: MovieManualImportItem,
    change: InputChanged<string>
  ) => void;
  onReleaseGroupBlur: (path: string) => void;
}

function MovieManualImportRow({
  item,
  isSelected,
  showMovie,
  isSelectionDisabled,
  qualityOptions,
  isReprocessing,
  onSelectedChange,
  onQualityChange,
  onEditionChange,
  onEditionBlur,
  onReleaseGroupChange,
  onReleaseGroupBlur,
}: RowProps) {
  const handleSelectedChange = useCallback(
    (change: CheckInputChanged) => {
      onSelectedChange(item, change);
    },
    [item, onSelectedChange]
  );

  const handleQualityChange = useCallback(
    (change: InputChanged<string>) => {
      onQualityChange(item, change);
    },
    [item, onQualityChange]
  );

  const handleEditionChange = useCallback(
    (change: InputChanged<string>) => {
      onEditionChange(item, change);
    },
    [item, onEditionChange]
  );

  const handleEditionBlur = useCallback(() => {
    onEditionBlur(item.path);
  }, [item.path, onEditionBlur]);

  const handleReleaseGroupChange = useCallback(
    (change: InputChanged<string>) => {
      onReleaseGroupChange(item, change);
    },
    [item, onReleaseGroupChange]
  );

  const handleReleaseGroupBlur = useCallback(() => {
    onReleaseGroupBlur(item.path);
  }, [item.path, onReleaseGroupBlur]);

  const qualityId = item.quality?.quality?.id ?? 0;
  const customFormatText = item.customFormats.length
    ? item.customFormats.map((format) => format.name).join(', ')
    : '-';
  const rejectionText = item.rejections.length
    ? item.rejections.map((rejection) => rejection.message).join('; ')
    : '-';

  return (
    <TableRow>
      <TableRowCell>
        <CheckInput
          name={`movieManualImport-${item.id}`}
          value={isSelected}
          ariaLabel={translate('SelectRow')}
          isDisabled={isSelectionDisabled}
          onChange={handleSelectedChange}
        />
      </TableRowCell>

      <TableRowCell>{item.relativePath || item.path}</TableRowCell>

      {showMovie ? (
        <TableRowCell>{item.movie?.title ?? '-'}</TableRowCell>
      ) : null}

      <TableRowCell>
        <SelectInput<string>
          name={`movieManualImportQuality-${item.id}`}
          value={qualityId}
          values={qualityOptions}
          isDisabled={
            isSelectionDisabled || isReprocessing || qualityOptions.length === 0
          }
          onChange={handleQualityChange}
        />
      </TableRowCell>

      <TableRowCell>
        <TextInput
          name={`movieManualImportEdition-${item.id}`}
          value={item.edition ?? ''}
          readOnly={isSelectionDisabled}
          onChange={handleEditionChange}
          onBlur={isSelectionDisabled ? undefined : handleEditionBlur}
        />
      </TableRowCell>

      <TableRowCell>
        <TextInput
          name={`movieManualImportReleaseGroup-${item.id}`}
          value={item.releaseGroup ?? ''}
          readOnly={isSelectionDisabled}
          onChange={handleReleaseGroupChange}
          onBlur={isSelectionDisabled ? undefined : handleReleaseGroupBlur}
        />
      </TableRowCell>

      <TableRowCell>{formatBytes(item.size)}</TableRowCell>

      <TableRowCell>
        {customFormatText} ({item.customFormatScore})
      </TableRowCell>

      <TableRowCell>{rejectionText}</TableRowCell>
    </TableRow>
  );
}

function MovieManualImportModal({ movie, isOpen, onModalClose }: Props) {
  const executeCommand = useExecuteCommand();
  const invalidateMovieManualImport = useInvalidateMovieManualImport();
  const isImporting = useCommandExecuting(CommandNames.MovieManualImport);
  const showMovie = movie == null;
  const initialPath = movie?.path ?? '';
  const columns = useMemo(() => getColumns(showMovie), [showMovie]);

  const [path, setPath] = useState(initialPath);
  const [scanPath, setScanPath] = useState(initialPath);
  const [items, setItems] = useState<MovieManualImportItem[]>([]);
  const [selectedPaths, setSelectedPaths] = useState<Set<string>>(
    () => new Set()
  );
  const [importMode, setImportMode] = useState<MovieImportMode>('auto');

  const { data, isFetching, isFetched, error, refetch } = useMovieManualImport(
    movie?.id,
    scanPath,
    isOpen
  );

  const { data: qualityDefinitions } = useMovieManualImportQualityDefinitions();

  const {
    reprocessMovieManualImport,
    isReprocessingMovieManualImport,
    reprocessMovieManualImportError,
  } = useReprocessMovieManualImport();

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    setPath(initialPath);
    setScanPath(initialPath);
    setItems([]);
    setSelectedPaths(new Set());
    setImportMode('auto');
  }, [initialPath, isOpen]);

  useEffect(() => {
    if (!isOpen || !isFetched) {
      return;
    }

    setItems([...data]);
    setSelectedPaths(
      new Set(
        data
          .filter(
            (item) =>
              item.movie != null &&
              item.movieFileId == null &&
              item.rejections.length === 0
          )
          .map((item) => item.path)
      )
    );
  }, [data, isFetched, isOpen]);

  const qualityOptions = useMemo<SelectInputOption[]>(
    () =>
      qualityDefinitions.map((definition) => ({
        key: definition.quality.id,
        value: definition.quality.name,
      })),
    [qualityDefinitions]
  );

  const selectedItems = useMemo(
    () => items.filter((item) => selectedPaths.has(item.path)),
    [items, selectedPaths]
  );

  const updateItem = useCallback(
    (pathToUpdate: string, changes: Partial<MovieManualImportItem>) => {
      setItems((current) =>
        current.map((item) =>
          item.path === pathToUpdate ? { ...item, ...changes } : item
        )
      );
    },
    []
  );

  const reprocessItem = useCallback(
    async (item: MovieManualImportItem) => {
      const result = await reprocessMovieManualImport([item]);
      const reprocessed = result[0];

      if (reprocessed) {
        setItems((current) =>
          current.map((candidate) =>
            candidate.path === reprocessed.path ? reprocessed : candidate
          )
        );
      }
    },
    [reprocessMovieManualImport]
  );

  const handlePathChange = useCallback(({ value }: InputChanged<string>) => {
    setPath(value);
  }, []);

  const handleRefresh = useCallback(() => {
    if (path === scanPath) {
      refetch();
      return;
    }

    setScanPath(path);
  }, [path, refetch, scanPath]);

  const handleImportModeChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setImportMode(value as MovieImportMode);
    },
    []
  );

  const handleSelectedChange = useCallback(
    (item: MovieManualImportItem, { value }: CheckInputChanged) => {
      setSelectedPaths((current) => {
        const next = new Set(current);

        if (value) {
          next.add(item.path);
        } else {
          next.delete(item.path);
        }

        return next;
      });
    },
    []
  );

  const handleQualityChange = useCallback(
    (item: MovieManualImportItem, { value }: InputChanged<string>) => {
      const qualityId = Number(value);
      const definition = qualityDefinitions.find(
        (candidate) => candidate.quality.id === qualityId
      );

      if (!definition) {
        return;
      }

      const quality: QualityModel = {
        quality: definition.quality,
        revision: item.quality.revision,
      };
      const updated = { ...item, quality };

      updateItem(item.path, { quality });
      reprocessItem(updated).catch(() => undefined);
    },
    [qualityDefinitions, reprocessItem, updateItem]
  );

  const handleEditionChange = useCallback(
    (item: MovieManualImportItem, { value }: InputChanged<string>) => {
      updateItem(item.path, { edition: value });
    },
    [updateItem]
  );

  const handleEditionBlur = useCallback(
    (pathToReprocess: string) => {
      const item = items.find(
        (candidate) => candidate.path === pathToReprocess
      );

      if (item) {
        reprocessItem(item).catch(() => undefined);
      }
    },
    [items, reprocessItem]
  );

  const handleReleaseGroupChange = useCallback(
    (item: MovieManualImportItem, { value }: InputChanged<string>) => {
      updateItem(item.path, { releaseGroup: value });
    },
    [updateItem]
  );

  const handleReleaseGroupBlur = useCallback(
    (pathToReprocess: string) => {
      const item = items.find(
        (candidate) => candidate.path === pathToReprocess
      );

      if (item) {
        reprocessItem(item).catch(() => undefined);
      }
    },
    [items, reprocessItem]
  );

  const handleImport = useCallback(() => {
    const files = selectedItems.flatMap((item) => {
      const movieId = movie?.id ?? item.movie?.id;

      if (!movieId) {
        return [];
      }

      return [
        {
          path: item.path,
          folderName: item.folderName ?? undefined,
          movieId,
          quality: item.quality,
          languages: item.languages,
          releaseGroup: item.releaseGroup ?? undefined,
          edition: item.edition ?? undefined,
          indexerFlags: item.indexerFlags,
          downloadId: item.downloadId ?? undefined,
        },
      ];
    });

    if (!files.length) {
      return;
    }

    executeCommand(
      {
        name: CommandNames.MovieManualImport,
        priority: 'high',
        importMode,
        files,
      },
      () => {
        invalidateMovieManualImport();
      }
    );

    onModalClose();
  }, [
    executeCommand,
    importMode,
    invalidateMovieManualImport,
    movie?.id,
    onModalClose,
    selectedItems,
  ]);

  const handleClose = useCallback(() => {
    if (!isImporting && !isReprocessingMovieManualImport) {
      onModalClose();
    }
  }, [isImporting, isReprocessingMovieManualImport, onModalClose]);

  return (
    <Modal
      isOpen={isOpen}
      size={sizes.EXTRA_LARGE}
      closeOnBackgroundClick={!isImporting && !isReprocessingMovieManualImport}
      onModalClose={handleClose}
    >
      <ModalContent onModalClose={handleClose}>
        <ModalHeader>
          {movie
            ? `${translate('ManualImport')} - ${movie.title}`
            : translate('ManualImport')}
        </ModalHeader>

        <ModalBody>
          <FormGroup>
            <FormLabel>{translate('Path')}</FormLabel>
            <FormInputGroup
              type={inputTypes.PATH}
              name="movieManualImportPath"
              value={path}
              includeFiles={true}
              buttons={
                <Button
                  isDisabled={isFetching || path.trim().length === 0}
                  onPress={handleRefresh}
                >
                  {translate('Refresh')}
                </Button>
              }
              onChange={handlePathChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('ImportMode')}</FormLabel>
            <SelectInput<string>
              name="movieManualImportMode"
              value={importMode}
              values={importModeOptions}
              isDisabled={isImporting}
              onChange={handleImportModeChange}
            />
          </FormGroup>

          {isFetching && !isFetched ? <LoadingIndicator /> : null}

          {!isFetching && error ? (
            <Alert kind={kinds.DANGER}>
              {translate('MovieManualImportLoadError')}
            </Alert>
          ) : null}

          {reprocessMovieManualImportError ? (
            <Alert kind={kinds.DANGER}>
              {getErrorMessage(reprocessMovieManualImportError)}
            </Alert>
          ) : null}

          {isFetched && !error && !items.length ? (
            <Alert kind={kinds.INFO}>
              {translate('MovieManualImportNoFiles')}
            </Alert>
          ) : null}

          {items.length ? (
            <Table columns={columns}>
              <TableBody>
                {items.map((item) => (
                  <MovieManualImportRow
                    key={item.path}
                    item={item}
                    isSelected={selectedPaths.has(item.path)}
                    showMovie={showMovie}
                    isSelectionDisabled={item.movie == null}
                    qualityOptions={qualityOptions}
                    isReprocessing={isReprocessingMovieManualImport}
                    onSelectedChange={handleSelectedChange}
                    onQualityChange={handleQualityChange}
                    onEditionChange={handleEditionChange}
                    onEditionBlur={handleEditionBlur}
                    onReleaseGroupChange={handleReleaseGroupChange}
                    onReleaseGroupBlur={handleReleaseGroupBlur}
                  />
                ))}
              </TableBody>
            </Table>
          ) : null}
        </ModalBody>

        <ModalFooter>
          <Button
            isDisabled={isImporting || isReprocessingMovieManualImport}
            onPress={handleClose}
          >
            {translate('Cancel')}
          </Button>

          <SpinnerButton
            kind={kinds.SUCCESS}
            isSpinning={isImporting}
            isDisabled={
              selectedItems.length === 0 || isReprocessingMovieManualImport
            }
            onPress={handleImport}
          >
            {translate('ImportSelected')}
          </SpinnerButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieManualImportModal;
