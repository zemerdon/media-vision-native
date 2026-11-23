import React, { useCallback, useState } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableSelectCell from 'Components/Table/Cells/TableSelectCell';
import Column from 'Components/Table/Column';
import TableRow from 'Components/Table/TableRow';
import { icons } from 'Helpers/Props';
import MovieReleaseSearchModal from 'Movie/Release/MovieReleaseSearchModal';
import { SelectStateInputProps } from 'typings/props';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import MovieWanted from './MovieWanted';

interface Props {
  item: MovieWanted;
  columns: Column[];
  qualityProfileName: string;
  status: string;
  onSearchPress: (movieId: number) => void;
}

function MovieWantedRow({
  item,
  columns,
  qualityProfileName,
  status,
  onSearchPress,
}: Props) {
  const { toggleSelected, useIsSelected } = useSelect<MovieWanted>();
  const isSelected = useIsSelected(item.id);
  const [isInteractiveSearchOpen, setIsInteractiveSearchOpen] = useState(false);

  const handleSelectedChange = useCallback(
    ({ id, value, shiftKey = false }: SelectStateInputProps) => {
      toggleSelected({ id, isSelected: value, shiftKey });
    },
    [toggleSelected]
  );

  const handleSearchPress = useCallback(() => {
    onSearchPress(item.id);
  }, [item.id, onSearchPress]);

  const handleInteractiveSearchPress = useCallback(() => {
    setIsInteractiveSearchOpen(true);
  }, []);

  const handleInteractiveSearchClose = useCallback(() => {
    setIsInteractiveSearchOpen(false);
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
                <Link to={`/movies/${item.id}`}>{item.title}</Link>
              </TableRowCell>
            );
          }

          if (column.name === 'year') {
            return (
              <TableRowCell key={column.name}>{item.year || '-'}</TableRowCell>
            );
          }

          if (column.name === 'qualityProfile') {
            return (
              <TableRowCell key={column.name}>
                {qualityProfileName}
              </TableRowCell>
            );
          }

          if (column.name === 'quality') {
            return (
              <TableRowCell key={column.name}>
                {item.quality?.quality?.name ?? '-'}
              </TableRowCell>
            );
          }

          if (column.name === 'size') {
            return (
              <TableRowCell key={column.name}>
                {item.size > 0 ? formatBytes(item.size) : '-'}
              </TableRowCell>
            );
          }

          if (column.name === 'status') {
            return <TableRowCell key={column.name}>{status}</TableRowCell>;
          }

          if (column.name === 'actions') {
            return (
              <TableRowCell key={column.name}>
                <IconButton
                  name={icons.SEARCH}
                  title={translate('AutomaticSearch')}
                  aria-label={translate('AutomaticSearch')}
                  onPress={handleSearchPress}
                />
                <IconButton
                  name={icons.INTERACTIVE}
                  title={translate('InteractiveSearch')}
                  aria-label={translate('InteractiveSearch')}
                  onPress={handleInteractiveSearchPress}
                />
              </TableRowCell>
            );
          }

          return null;
        })}
      </TableRow>

      <MovieReleaseSearchModal
        movie={item}
        isOpen={isInteractiveSearchOpen}
        onModalClose={handleInteractiveSearchClose}
      />
    </>
  );
}

export default MovieWantedRow;
