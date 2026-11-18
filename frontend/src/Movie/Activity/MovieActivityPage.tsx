import React from 'react';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import { kinds } from 'Helpers/Props';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import MovieBlocklistRow from './MovieBlocklistRow';
import MovieQueueRow from './MovieQueueRow';
import {
  useMovieBlocklist,
  useMovieHistory,
  useMovieQueue,
} from './useMovieActivity';

const queueColumns: Column[] = [
  { name: 'movie', label: () => translate('Movie'), isVisible: true },
  { name: 'release', label: () => translate('SourceTitle'), isVisible: true },
  {
    name: 'downloadClient',
    label: () => translate('DownloadClient'),
    isVisible: true,
  },
  { name: 'category', label: () => translate('Category'), isVisible: true },
  { name: 'size', label: () => translate('Size'), isVisible: true },
  { name: 'progress', label: () => translate('Progress'), isVisible: true },
  { name: 'status', label: () => translate('Status'), isVisible: true },
  { name: 'actions', label: () => '', isVisible: true },
];

const historyColumns: Column[] = [
  { name: 'date', label: () => translate('Date'), isVisible: true },
  { name: 'eventType', label: () => translate('EventType'), isVisible: true },
  {
    name: 'sourceTitle',
    label: () => translate('SourceTitle'),
    isVisible: true,
  },
  {
    name: 'downloadClient',
    label: () => translate('DownloadClient'),
    isVisible: true,
  },
  { name: 'message', label: () => translate('Message'), isVisible: true },
];

const blocklistColumns: Column[] = [
  { name: 'movie', label: () => translate('Movie'), isVisible: true },
  { name: 'date', label: () => translate('Date'), isVisible: true },
  {
    name: 'sourceTitle',
    label: () => translate('SourceTitle'),
    isVisible: true,
  },
  { name: 'indexer', label: () => translate('Indexer'), isVisible: true },
  { name: 'message', label: () => translate('Message'), isVisible: true },
  { name: 'actions', label: () => '', isVisible: true },
];

function MovieActivityPage() {
  const queue = useMovieQueue();
  const history = useMovieHistory();
  const blocklist = useMovieBlocklist();

  return (
    <PageContent title={translate('MovieActivity')}>
      <PageContentBody>
        <FieldSet legend={translate('MovieQueue')}>
          {queue.isFetching && !queue.isFetched ? <LoadingIndicator /> : null}

          {!queue.isFetching && queue.error ? (
            <Alert kind={kinds.DANGER}>{getErrorMessage(queue.error)}</Alert>
          ) : null}

          {!queue.isFetching && !queue.error && queue.data.length === 0 ? (
            <Alert kind={kinds.INFO}>
              {translate('NoActiveMovieDownloads')}
            </Alert>
          ) : null}

          {queue.data.length > 0 ? (
            <Table columns={queueColumns}>
              <TableBody>
                {queue.data.map((item) => (
                  <MovieQueueRow
                    key={item.id}
                    item={item}
                    columns={queueColumns}
                  />
                ))}
              </TableBody>
            </Table>
          ) : null}
        </FieldSet>

        <FieldSet legend={translate('MovieHistory')}>
          {history.isFetching && !history.isFetched ? (
            <LoadingIndicator />
          ) : null}

          {!history.isFetching && history.error ? (
            <Alert kind={kinds.DANGER}>{getErrorMessage(history.error)}</Alert>
          ) : null}

          {!history.isFetching &&
          !history.error &&
          history.data.length === 0 ? (
            <Alert kind={kinds.INFO}>{translate('NoMovieHistory')}</Alert>
          ) : null}

          {history.data.length > 0 ? (
            <Table columns={historyColumns}>
              <TableBody>
                {history.data.map((item) => (
                  <TableRow key={item.id}>
                    <TableRowCell>
                      {new Date(item.date).toLocaleString()}
                    </TableRowCell>
                    <TableRowCell>{item.eventType}</TableRowCell>
                    <TableRowCell>{item.sourceTitle}</TableRowCell>
                    <TableRowCell>
                      {item.data?.downloadClientName ||
                        item.data?.downloadClient ||
                        '-'}
                    </TableRowCell>
                    <TableRowCell>{item.data?.message || '-'}</TableRowCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          ) : null}
        </FieldSet>

        <FieldSet legend={translate('MovieBlocklist')}>
          {blocklist.isFetching && !blocklist.isFetched ? (
            <LoadingIndicator />
          ) : null}

          {!blocklist.isFetching && blocklist.error ? (
            <Alert kind={kinds.DANGER}>
              {getErrorMessage(blocklist.error)}
            </Alert>
          ) : null}

          {!blocklist.isFetching &&
          !blocklist.error &&
          blocklist.data.length === 0 ? (
            <Alert kind={kinds.INFO}>{translate('NoMovieBlocklist')}</Alert>
          ) : null}

          {blocklist.data.length > 0 ? (
            <Table columns={blocklistColumns}>
              <TableBody>
                {blocklist.data.map((item) => (
                  <MovieBlocklistRow
                    key={item.id}
                    item={item}
                    columns={blocklistColumns}
                  />
                ))}
              </TableBody>
            </Table>
          ) : null}
        </FieldSet>
      </PageContentBody>
    </PageContent>
  );
}

export default MovieActivityPage;
