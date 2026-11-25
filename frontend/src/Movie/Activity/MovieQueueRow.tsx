import classNames from 'classnames';
import React, { useCallback, useState } from 'react';
import QueueRemovalOptions, {
  defaultQueueRemovalOptions,
} from 'Activity/Queue/QueueRemovalOptions';
import { QueueRemovalModal } from 'Activity/Queue/RemoveQueueItemModal';
import { useSelect } from 'App/Select/SelectContext';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import ProgressBar from 'Components/ProgressBar';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableSelectCell from 'Components/Table/Cells/TableSelectCell';
import Column from 'Components/Table/Column';
import TableRow from 'Components/Table/TableRow';
import Popover from 'Components/Tooltip/Popover';
import { icons } from 'Helpers/Props';
import { SelectStateInputProps } from 'typings/props';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import { MovieQueueItem } from './MovieActivity';
import { useRemoveMovieQueueItem } from './useMovieActivity';
import styles from './MovieQueueRow.css';

interface MovieQueueRowProps {
  item: MovieQueueItem;
  columns: Column[];
}

function MovieQueueRow({ item, columns }: MovieQueueRowProps) {
  const [isRemoveModalOpen, setIsRemoveModalOpen] = useState(false);
  const [removalOptions, setRemovalOptions] = useState<QueueRemovalOptions>(
    () => ({ ...defaultQueueRemovalOptions })
  );
  const { removeMovieQueueItem, isRemovingMovieQueueItem } =
    useRemoveMovieQueueItem(item.id);
  const { toggleSelected, useIsSelected } = useSelect<MovieQueueItem>();
  const isSelected = useIsSelected(item.id);

  const pendingReasonLabels: Record<string, string> = {
    downloadClientUnavailable: translate('DownloadClientUnavailable'),
    delay: translate('Delay'),
    fallback: translate('Fallback'),
  };
  const pendingReason = item.pendingReason
    ? pendingReasonLabels[item.pendingReason]
    : undefined;
  const pendingStatus = pendingReason
    ? `${translate('Pending')} — ${pendingReason}`
    : translate('Pending');

  const statusMessages = (item.statusMessages ?? [])
    .flatMap((entry) => entry.messages ?? [])
    .filter(Boolean);
  const stateLabels: Record<string, string> = {
    importBlocked: 'Import Blocked',
    importPending: 'Import Pending',
    importing: 'Importing',
    downloaded: 'Downloaded',
    downloading: 'Downloading',
    pending: 'Pending',
    failed: 'Failed',
    warning: 'Warning',
    completed: 'Completed',
    paused: 'Paused',
    queued: 'Queued',
  };
  const rawStatus = item.isPending ? pendingStatus : item.state || item.status;
  const readableStatus = stateLabels[rawStatus] ?? rawStatus;
  const isImportBlocked = item.state === 'importBlocked';
  const statusExplanation = isImportBlocked
    ? 'Media Vision has retained the existing file. This completed download was not imported automatically. Review the recorded reason below before taking any manual action.'
    : 'The status shows the download or import stage reported by this manager.';

  const progress =
    item.size > 0
      ? Math.max(
          0,
          Math.min(100, ((item.size - item.sizeLeft) / item.size) * 100)
        )
      : 0;

  const handleSelectedChange = useCallback(
    ({ id, value, shiftKey = false }: SelectStateInputProps) => {
      toggleSelected({ id, isSelected: value, shiftKey });
    },
    [toggleSelected]
  );

  const handleRemovePress = useCallback(() => {
    setIsRemoveModalOpen(true);
  }, []);

  const handleRemoveConfirm = useCallback(() => {
    removeMovieQueueItem(removalOptions);
    setIsRemoveModalOpen(false);
  }, [removeMovieQueueItem, removalOptions]);

  const handleRemoveClose = useCallback(() => {
    setIsRemoveModalOpen(false);
  }, []);

  return (
    <>
      <TableRow>
        <TableSelectCell
          id={item.id}
          isSelected={isSelected}
          onSelectedChange={handleSelectedChange}
        />

        {columns.map((column) => {
          if (!column.isVisible) {
            return null;
          }

          if (column.name === 'movie') {
            return (
              <TableRowCell key={column.name}>
                {item.movieTitle} {item.movieYear ? `(${item.movieYear})` : ''}
              </TableRowCell>
            );
          }

          if (column.name === 'release') {
            return <TableRowCell key={column.name}>{item.title}</TableRowCell>;
          }

          if (column.name === 'downloadClient') {
            return (
              <TableRowCell key={column.name}>
                {item.downloadClient || '-'}
              </TableRowCell>
            );
          }

          if (column.name === 'category') {
            return (
              <TableRowCell key={column.name}>
                {item.category || '-'}
              </TableRowCell>
            );
          }

          if (column.name === 'size') {
            return (
              <TableRowCell key={column.name}>
                {formatBytes(item.size)}
              </TableRowCell>
            );
          }

          if (column.name === 'progress' && item.isPending) {
            return <TableRowCell key={column.name}>—</TableRowCell>;
          }

          if (column.name === 'progress') {
            return (
              <TableRowCell key={column.name}>
                <ProgressBar
                  ariaLabel={translate('DownloadProgressForTitle', {
                    title: item.title,
                  })}
                  progress={progress}
                  title={`${progress.toFixed(1)}%`}
                />
              </TableRowCell>
            );
          }

          if (column.name === 'status') {
            return (
              <TableRowCell key={column.name}>
                <Popover
                  accessibleLabel={`Explain ${readableStatus} for ${
                    item.movieTitle || item.title
                  }`}
                  contentRole="dialog"
                  title={`${readableStatus} — ${item.movieTitle || item.title}`}
                  anchor={
                    <button
                      type="button"
                      className={classNames(
                        styles.statusButton,
                        (item.state === 'downloading' || item.status === 'downloading') &&
                          styles.downloading,
                        (item.state === 'warning' || item.state === 'importPending') &&
                          styles.warning,
                        (item.state === 'failed' || isImportBlocked) && styles.error
                      )}
                      title="Click to explain this status"
                    >
                      {readableStatus}
                      <span className={styles.info} aria-hidden="true">ⓘ</span>
                    </button>
                  }
                  body={
                    <div>
                      <p>{statusExplanation}</p>
                      {statusMessages.length ? (
                        <ul>
                          {statusMessages.map((message, index) => (
                            <li key={index}>{message}</li>
                          ))}
                        </ul>
                      ) : (
                        <p>No detailed reason was recorded for this item.</p>
                      )}
                      {isImportBlocked ? (
                        <p>
                          Check the Movie Quality Profile, existing file and
                          download release before attempting manual import.
                          Removing the queue item can also remove client files
                          depending on the chosen removal option.
                        </p>
                      ) : null}
                    </div>
                  }
                />
              </TableRowCell>
            );
          }

          if (column.name === 'actions') {
            return (
              <TableRowCell key={column.name}>
                <SpinnerIconButton
                  title={translate('RemoveFromQueue')}
                  name={icons.REMOVE}
                  isSpinning={isRemovingMovieQueueItem}
                  onPress={handleRemovePress}
                />
              </TableRowCell>
            );
          }

          return null;
        })}
      </TableRow>

      <QueueRemovalModal
        isOpen={isRemoveModalOpen}
        sourceTitle={item.title}
        canChangeCategory={item.downloadClientHasPostImportCategory}
        canIgnore={item.movieId > 0 && !item.isPending}
        isPending={!!item.isPending}
        downloadClient={item.downloadClient}
        removalOptions={removalOptions}
        onRemovalOptionsChange={setRemovalOptions}
        onRemovePress={handleRemoveConfirm}
        onModalClose={handleRemoveClose}
      />
    </>
  );
}

export default MovieQueueRow;
