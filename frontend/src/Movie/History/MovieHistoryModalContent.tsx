import React from 'react';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import { kinds } from 'Helpers/Props';
import { useMovieHistory } from 'Movie/Activity/useMovieActivity';
import translate from 'Utilities/String/translate';
import MovieHistoryMarkAsFailedButton from './MovieHistoryMarkAsFailedButton';

const columns: Column[] = [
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
  { name: 'date', label: () => translate('Date'), isVisible: true },
  { name: 'message', label: () => translate('Message'), isVisible: true },
  { name: 'actions', label: '', isVisible: true, isModifiable: 'disabled' },
];

interface Props {
  movieId: number;
  onModalClose: () => void;
}

function MovieHistoryModalContent({ movieId, onModalClose }: Props) {
  const { isFetching, isFetched, error, data } = useMovieHistory(movieId);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>{translate('History')}</ModalHeader>

      <ModalBody>
        {isFetching && !isFetched ? <LoadingIndicator /> : null}

        {!isFetching && error ? (
          <Alert kind={kinds.DANGER}>{translate('HistoryLoadError')}</Alert>
        ) : null}

        {isFetched && !error && !data.length ? (
          <div>{translate('NoHistory')}</div>
        ) : null}

        {isFetched && !error && data.length ? (
          <Table columns={columns}>
            <TableBody>
              {data.map((item) => (
                <TableRow key={item.id}>
                  <TableRowCell>{item.eventType}</TableRowCell>
                  <TableRowCell>{item.sourceTitle}</TableRowCell>
                  <TableRowCell>
                    {item.data?.downloadClientName ||
                      item.data?.downloadClient ||
                      '-'}
                  </TableRowCell>
                  <TableRowCell>
                    {new Date(item.date).toLocaleString()}
                  </TableRowCell>
                  <TableRowCell>{item.data?.message || '-'}</TableRowCell>
                  <TableRowCell>
                    {item.eventType === 'downloadGrabbed' ? (
                      <MovieHistoryMarkAsFailedButton
                        id={item.id}
                        sourceTitle={item.sourceTitle}
                      />
                    ) : null}
                  </TableRowCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        ) : null}
      </ModalBody>

      <ModalFooter>
        <Button onPress={onModalClose}>{translate('Close')}</Button>
      </ModalFooter>
    </ModalContent>
  );
}

export default MovieHistoryModalContent;
