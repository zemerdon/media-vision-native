import React, { useCallback } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableSelectCell from 'Components/Table/Cells/TableSelectCell';
import Column from 'Components/Table/Column';
import TableRow from 'Components/Table/TableRow';
import { icons } from 'Helpers/Props';
import { SelectStateInputProps } from 'typings/props';
import translate from 'Utilities/String/translate';
import { MovieBlocklistItem } from './MovieActivity';
import { useDeleteMovieBlocklist } from './useMovieActivity';

interface MovieBlocklistRowProps {
  item: MovieBlocklistItem;
  columns: Column[];
}

function MovieBlocklistRow({ item, columns }: MovieBlocklistRowProps) {
  const { deleteMovieBlocklist, isDeletingMovieBlocklist } =
    useDeleteMovieBlocklist(item.id);
  const { toggleSelected, useIsSelected } = useSelect<MovieBlocklistItem>();
  const isSelected = useIsSelected(item.id);

  const handleSelectedChange = useCallback(
    ({ id, value, shiftKey = false }: SelectStateInputProps) => {
      toggleSelected({ id, isSelected: value, shiftKey });
    },
    [toggleSelected]
  );

  const handleDeletePress = useCallback(() => {
    deleteMovieBlocklist();
  }, [deleteMovieBlocklist]);

  return (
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
              {item.movieTitle || translate('Unknown')}
              {item.movieYear ? ` (${item.movieYear})` : ''}
            </TableRowCell>
          );
        }

        if (column.name === 'date') {
          return (
            <TableRowCell key={column.name}>
              {new Date(item.date).toLocaleString()}
            </TableRowCell>
          );
        }

        if (column.name === 'sourceTitle') {
          return (
            <TableRowCell key={column.name}>{item.sourceTitle}</TableRowCell>
          );
        }

        if (column.name === 'indexer') {
          return (
            <TableRowCell key={column.name}>{item.indexer || '-'}</TableRowCell>
          );
        }

        if (column.name === 'message') {
          return (
            <TableRowCell key={column.name}>{item.message || '-'}</TableRowCell>
          );
        }

        if (column.name === 'actions') {
          return (
            <TableRowCell key={column.name}>
              <SpinnerIconButton
                title={translate('RemoveFromMovieBlocklist')}
                aria-label={translate('RemoveFromMovieBlocklist')}
                name={icons.DELETE}
                isSpinning={isDeletingMovieBlocklist}
                onPress={handleDeletePress}
              />
            </TableRowCell>
          );
        }

        return null;
      })}
    </TableRow>
  );
}

export default MovieBlocklistRow;
