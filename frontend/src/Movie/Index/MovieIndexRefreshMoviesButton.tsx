import { useQueryClient } from '@tanstack/react-query';
import React, { useCallback, useEffect, useRef } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import CommandNames from 'Commands/CommandNames';
import { useCommand, useExecuteCommand } from 'Commands/useCommands';
import Alert from 'Components/Alert';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import { icons, kinds } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import { movieApiQueryKey } from 'Movie/movieApi';
import { useMovieIndex } from 'Movie/useMovieIndex';
import translate from 'Utilities/String/translate';

interface Props {
  isSelectMode: boolean;
  selectedFilterKey: string | number;
}

function MovieIndexRefreshMoviesButton({
  isSelectMode,
  selectedFilterKey,
}: Props) {
  const { data, totalItems } = useMovieIndex();
  const { anySelected, getSelectedIds } = useSelect<Movie>();
  const executeCommand = useExecuteCommand();
  const queryClient = useQueryClient();
  const command = useCommand(CommandNames.RefreshMovies);
  const lastFinishedId = useRef<number | null>(null);

  const isRefreshing = command?.status === 'queued' ||
    command?.status === 'started';
  const hasSelected = isSelectMode && anySelected;
  const isAll = !hasSelected && selectedFilterKey === 'all';

  let label = translate('UpdateAll');
  if (hasSelected) {
    label = translate('UpdateSelected');
  } else if (!isAll) {
    label = translate('UpdateFiltered');
  }

  const onPress = useCallback(() => {
    if (isRefreshing) {
      return;
    }

    // The original synchronous POST had no observable progress and timed
    // out on larger libraries. A command returns immediately and is tracked.
    executeCommand({
      name: CommandNames.RefreshMovies,
      all: isAll,
      movieIds: isAll
        ? []
        : hasSelected ? getSelectedIds() : data.map((movie) => movie.id),
    });
  }, [data, executeCommand, getSelectedIds, hasSelected, isAll, isRefreshing]);

  useEffect(() => {
    if (!command ||
        (command.status !== 'completed' && command.status !== 'failed') ||
        lastFinishedId.current === command.id) {
      return;
    }

    lastFinishedId.current = command.id;
    for (const path of [
      '/movie', '/moviefile', '/movie/credit',
      '/movie/extrafile', '/movie/collection',
    ]) {
      queryClient.invalidateQueries({ queryKey: movieApiQueryKey(path) });
    }
  }, [command, queryClient]);

  return (
    <>
      {command?.status === 'failed' ? (
        <Alert kind={kinds.DANGER}>
          Movie metadata refresh reported failures. See System → Tasks
          and the Movie logs for details.
        </Alert>
      ) : null}
      <PageToolbarButton
        label={isRefreshing ? 'Updating Movies…' : label}
        isSpinning={isRefreshing}
        isDisabled={!totalItems || isRefreshing}
        iconName={icons.REFRESH}
        onPress={onPress}
      />
      {isRefreshing && command?.message ? (
        <span role="status" aria-live="polite" title={command.message}>
          {command.message}
        </span>
      ) : null}
    </>
  );
}

export default MovieIndexRefreshMoviesButton;
