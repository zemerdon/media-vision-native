import React, { useCallback } from 'react';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableRow from 'Components/Table/TableRow';
import { icons, kinds } from 'Helpers/Props';
import { useRescanMovie } from 'Movie/Files/useMovieFileActions';
import Movie from 'Movie/Movie';
import MovieQualityProfileSelect from 'Movie/Quality/MovieQualityProfileSelect';
import MovieTagsEditor from 'Movie/Tags/MovieTagsEditor';
import { QualityProfileModel } from 'Settings/Profiles/Quality/useQualityProfiles';
import translate from 'Utilities/String/translate';

interface MovieIndexRowProps {
  movie: Movie;
  qualityProfiles: readonly QualityProfileModel[];
  onSearchPress: (movie: Movie) => void;
  onRenamePress: (movie: Movie) => void;
  onDeletePress: (movie: Movie) => void;
}

function MovieIndexRow({
  movie,
  qualityProfiles,
  onSearchPress,
  onRenamePress,
  onDeletePress,
}: MovieIndexRowProps) {
  const { rescanMovie, isRescanning } = useRescanMovie(movie.id);

  const handleSearchPress = useCallback(() => {
    onSearchPress(movie);
  }, [movie, onSearchPress]);

  const handleRescanPress = useCallback(() => {
    rescanMovie();
  }, [rescanMovie]);

  const handleRenamePress = useCallback(() => {
    onRenamePress(movie);
  }, [movie, onRenamePress]);

  const handleDeletePress = useCallback(() => {
    onDeletePress(movie);
  }, [movie, onDeletePress]);

  return (
    <TableRow>
      <TableRowCell>
        <strong>{movie.title}</strong>
      </TableRowCell>
      <TableRowCell>{movie.year || '-'}</TableRowCell>
      <TableRowCell>{movie.imdbId}</TableRowCell>
      <TableRowCell>
        <Label
          kind={movie.metadataSource === 'imdb' ? kinds.WARNING : kinds.INFO}
        >
          {movie.metadataSource === 'imdb' ? 'IMDb' : 'TMDB'}
        </Label>
      </TableRowCell>
      <TableRowCell>
        {movie.monitored ? translate('Yes') : translate('No')}
      </TableRowCell>
      <TableRowCell>
        <MovieQualityProfileSelect movie={movie} profiles={qualityProfiles} />
      </TableRowCell>
      <TableRowCell>
        <MovieTagsEditor movie={movie} />
      </TableRowCell>
      <TableRowCell>
        <IconButton
          title={translate('Search')}
          aria-label={translate('Search')}
          name={icons.SEARCH}
          onPress={handleSearchPress}
        />
        <SpinnerIconButton
          title={translate('MovieRescan')}
          aria-label={translate('MovieRescan')}
          name={icons.REFRESH}
          spinningName={icons.REFRESH}
          isSpinning={isRescanning}
          onPress={handleRescanPress}
        />
        <IconButton
          title={translate('MovieRenameFiles')}
          aria-label={translate('MovieRenameFiles')}
          name={icons.ORGANIZE}
          onPress={handleRenamePress}
        />
        <IconButton
          title={translate('MovieDelete')}
          aria-label={translate('MovieDelete')}
          name={icons.DELETE}
          onPress={handleDeletePress}
        />
      </TableRowCell>
    </TableRow>
  );
}

export default MovieIndexRow;
