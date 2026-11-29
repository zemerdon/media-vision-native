import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import Alert from 'Components/Alert';
import Icon from 'Components/Icon';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import MonitorToggleButton from 'Components/MonitorToggleButton';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarBackButton from 'Components/Page/Toolbar/PageToolbarBackButton';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import SourceBadge from 'Components/SourceBadge';
import Tooltip from 'Components/Tooltip/Tooltip';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { align, icons, kinds, sizes, tooltipPositions } from 'Helpers/Props';
import MovieDeleteModal from 'Movie/Delete/MovieDeleteModal';
import MovieEditModal from 'Movie/Edit/MovieEditModal';
import MovieManageFilesModal from 'Movie/Files/MovieManageFilesModal';
import { useMovieFiles, useRescanMovie } from 'Movie/Files/useMovieFileActions';
import getMovieArtworkSource, {
  MovieArtworkSetting,
} from 'Movie/getMovieArtworkSource';
import MovieHistoryModal from 'Movie/History/MovieHistoryModal';
import MovieManualImportModal from 'Movie/ManualImport/MovieManualImportModal';
import MovieMoveModal from 'Movie/Move/MovieMoveModal';
import Movie from 'Movie/Movie';
import MoviePoster from 'Movie/MoviePoster';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import MovieReleaseSearchModal from 'Movie/Release/MovieReleaseSearchModal';
import MovieRenameModal from 'Movie/Rename/MovieRenameModal';
import MovieTagList from 'Movie/Tags/MovieTagList';
import {
  useMovies,
  useRefreshMovie,
  useSetMovieMonitored,
} from 'Movie/useMovies';
import styles from 'Series/Details/SeriesDetails.css';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import MovieDetailsFile from './MovieDetailsFile';
import MovieDetailsMetadata from './MovieDetailsMetadata';
import MovieFixMatchModal from './MovieFixMatchModal';

function getFanartUrl(movie: Movie) {
  const image = movie.images?.find((item) => item.coverType === 'fanart');
  return image?.url || image?.remoteUrl || null;
}

interface MovieArtworkPreferences {
  artworkSource: MovieArtworkSetting;
}

function MovieDetailsPage() {
  const { movieId } = useParams<{ movieId: string }>();
  const navigate = useNavigate();
  const id = Number(movieId);
  const { data: movies, isFetching, isFetched, error } = useMovies();
  const executeCommand = useExecuteCommand();
  const isAutomaticSearchRunning = useCommandExecuting(
    CommandNames.MovieSearch,
    { movieIds: [id] }
  );
  const movie = movies.find((item) => item.id === id) ?? null;
  const { data: qualityProfiles } = useMovieQualityProfiles();
  const artworkSettings = useApiQuery<MovieArtworkPreferences>({
    path: '/movie/metadata-preferences',
    apiRoot: '/api/v3',
    queryOptions: {
      enabled: id > 0 && movie?.metadataSource === 'imdb',
      staleTime: 60_000,
    },
  });
  const {
    data: movieFiles,
    isFetching: areFilesFetching,
    isFetched: areFilesFetched,
    error: filesError,
  } = useMovieFiles(id);
  const { refreshMovieAsync, isRefreshingMovie, refreshMovieError } =
    useRefreshMovie(id);
  const { rescanMovieAsync, isRescanning, rescanError } = useRescanMovie(id);
  const { setMovieMonitored, isSettingMovieMonitored } =
    useSetMovieMonitored(id);

  const [isInteractiveSearchOpen, setIsInteractiveSearchOpen] = useState(false);
  const [isRenameOpen, setIsRenameOpen] = useState(false);
  const [isManualImportOpen, setIsManualImportOpen] = useState(false);
  const [isMoveOpen, setIsMoveOpen] = useState(false);
  const [isManageFilesOpen, setIsManageFilesOpen] = useState(false);
  const [isHistoryOpen, setIsHistoryOpen] = useState(false);
  const [isEditOpen, setIsEditOpen] = useState(false);
  const [isFixMatchOpen, setIsFixMatchOpen] = useState(false);
  const [isDeleteOpen, setIsDeleteOpen] = useState(false);

  useEffect(() => {
    if (isFetched && !isFetching && !movie && id > 0) {
      navigate('/movies', { replace: true });
    }
  }, [id, isFetched, isFetching, movie, navigate]);

  const fanartUrl = useMemo(
    () => (movie ? getFanartUrl(movie) : null),
    [movie]
  );

  const artworkAttribution = movie
    ? getMovieArtworkSource(
        movie.images,
        movie.metadataSource,
        artworkSettings.data?.artworkSource
      )
    : null;

  const externalLinks = useMemo(() => {
    const links: { name: string; url: string }[] = [];

    if (movie?.imdbId) {
      links.push({
        name: 'IMDb',
        url: `https://www.imdb.com/title/${movie.imdbId}/`,
      });
    }

    if (movie?.tmdbId && movie.tmdbId > 0) {
      links.push({
        name: 'TMDb',
        url: `https://www.themoviedb.org/movie/${movie.tmdbId}`,
      });
    }

    return links;
  }, [movie?.imdbId, movie?.tmdbId]);

  const { previousMovie, nextMovie } = useMemo(() => {
    const sorted = [...movies].sort((left, right) =>
      (left.sortTitle || left.title).localeCompare(
        right.sortTitle || right.title
      )
    );
    const index = sorted.findIndex((item) => item.id === id);

    if (index === -1 || sorted.length < 2) {
      return { previousMovie: undefined, nextMovie: undefined };
    }

    return {
      previousMovie: sorted[index - 1] ?? sorted[sorted.length - 1],
      nextMovie: sorted[index + 1] ?? sorted[0],
    };
  }, [id, movies]);

  const qualityProfile = qualityProfiles.find(
    (profile) => profile.id === movie?.qualityProfileId
  );

  const handleRefreshPress = useCallback(async () => {
    try {
      await refreshMovieAsync();
      await rescanMovieAsync();
    } catch {
      // The mutation errors are shown directly in the details view.
    }
  }, [refreshMovieAsync, rescanMovieAsync]);

  const handleAutomaticSearchPress = useCallback(() => {
    executeCommand({
      name: CommandNames.MovieSearch,
      movieIds: [id],
    });
  }, [executeCommand, id]);

  const handleInteractiveSearchPress = useCallback(() => {
    setIsInteractiveSearchOpen(true);
  }, []);

  const handleInteractiveSearchClose = useCallback(() => {
    setIsInteractiveSearchOpen(false);
  }, []);

  const handleRenamePress = useCallback(() => {
    setIsRenameOpen(true);
  }, []);

  const handleRenameClose = useCallback(() => {
    setIsRenameOpen(false);
  }, []);

  const handleManualImportPress = useCallback(() => {
    setIsManualImportOpen(true);
  }, []);

  const handleManualImportClose = useCallback(() => {
    setIsManualImportOpen(false);
  }, []);

  const handleMovePress = useCallback(() => {
    setIsMoveOpen(true);
  }, []);

  const handleMoveClose = useCallback(() => {
    setIsMoveOpen(false);
  }, []);

  const handleManageFilesPress = useCallback(() => {
    setIsManageFilesOpen(true);
  }, []);

  const handleManageFilesClose = useCallback(() => {
    setIsManageFilesOpen(false);
  }, []);

  const handleHistoryPress = useCallback(() => {
    setIsHistoryOpen(true);
  }, []);

  const handleHistoryClose = useCallback(() => {
    setIsHistoryOpen(false);
  }, []);

  const handleFixMatchPress = useCallback(() => {
    setIsFixMatchOpen(true);
  }, []);

  const handleFixMatchClose = useCallback(() => {
    setIsFixMatchOpen(false);
  }, []);

  const handleEditPress = useCallback(() => {
    setIsEditOpen(true);
  }, []);

  const handleEditClose = useCallback(() => {
    setIsEditOpen(false);
  }, []);

  const handleDeletePress = useCallback(() => {
    setIsDeleteOpen(true);
  }, []);

  const handleDeleteClose = useCallback(() => {
    setIsDeleteOpen(false);
  }, []);

  const handleMonitorToggle = useCallback(
    (value: boolean) => {
      setMovieMonitored({ monitored: value });
    },
    [setMovieMonitored]
  );

  const handleMonitoringPress = useCallback(() => {
    if (movie) {
      setMovieMonitored({ monitored: !movie.monitored });
    }
  }, [movie, setMovieMonitored]);

  if (isFetching && !isFetched) {
    return (
      <PageContent title={translate('Movies')}>
        <PageContentBody>
          <LoadingIndicator />
        </PageContentBody>
      </PageContent>
    );
  }

  if (error) {
    return (
      <PageContent title={translate('Movies')}>
        <PageContentBody>
          <Alert kind={kinds.DANGER}>{translate('MovieLoadError')}</Alert>
        </PageContentBody>
      </PageContent>
    );
  }

  if (!movie) {
    return null;
  }

  const fileCount = movieFiles.length;
  const fileCountText =
    fileCount === 1
      ? `1 ${translate('MovieFile')}`
      : `${String(fileCount)} ${translate('MovieFiles')}`;

  return (
    <PageContent title={movie.title}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarBackButton fallback="/movies" />
          <PageToolbarSeparator />
          <PageToolbarButton
            label={translate('RefreshAndScan')}
            iconName={icons.REFRESH}
            spinningName={icons.REFRESH}
            isSpinning={isRefreshingMovie || isRescanning}
            onPress={handleRefreshPress}
          />

          <PageToolbarButton
            label={translate('SearchMovie')}
            iconName={icons.SEARCH}
            isDisabled={!movie.monitored || isAutomaticSearchRunning}
            isSpinning={isAutomaticSearchRunning}
            onPress={handleAutomaticSearchPress}
          />

          <PageToolbarButton
            label={translate('InteractiveSearch')}
            iconName={icons.INTERACTIVE}
            onPress={handleInteractiveSearchPress}
          />

          <PageToolbarSeparator />

          <PageToolbarButton
            label={translate('ManualImport')}
            iconName={icons.INTERACTIVE}
            onPress={handleManualImportPress}
          />

          <PageToolbarButton
            label={translate('PreviewRename')}
            iconName={icons.ORGANIZE}
            isDisabled={!fileCount}
            onPress={handleRenamePress}
          />

          <PageToolbarButton
            label={translate('MoveFiles')}
            iconName={icons.ROOT_FOLDER}
            onPress={handleMovePress}
          />

          <PageToolbarButton
            label={translate('ManageFiles')}
            iconName={icons.EPISODE_FILE}
            onPress={handleManageFilesPress}
          />

          <PageToolbarButton
            label={translate('History')}
            iconName={icons.HISTORY}
            onPress={handleHistoryPress}
          />

          <PageToolbarSeparator />

          <PageToolbarButton
            label={translate('Monitoring')}
            iconName={movie.monitored ? icons.MONITORED : icons.UNMONITORED}
            onPress={handleMonitoringPress}
          />

          <PageToolbarButton
            label="Fix Match"
            iconName={icons.EDIT}
            onPress={handleFixMatchPress}
          />

          <PageToolbarButton
            label={translate('Edit')}
            iconName={icons.EDIT}
            onPress={handleEditPress}
          />

          <PageToolbarButton
            label={translate('Delete')}
            iconName={icons.DELETE}
            onPress={handleDeletePress}
          />
        </PageToolbarSection>

        <PageToolbarSection alignContent={align.RIGHT} />
      </PageToolbar>

      <PageContentBody
        innerClassName={styles.innerContentBody}
        scrollPositionKey={`movieDetails-${movie.id}`}
      >
        <div className={styles.header}>
          <div
            className={styles.backdrop}
            style={
              fanartUrl ? { backgroundImage: `url(${fanartUrl})` } : undefined
            }
          >
            <div className={styles.backdropOverlay} />
          </div>

          <div className={styles.headerContent}>
            <MoviePoster movie={movie} className={styles.poster} size={500} />

            <div className={styles.info}>
              <div className={styles.titleRow}>
                <div className={styles.titleContainer}>
                  <div className={styles.toggleMonitoredContainer}>
                    <MonitorToggleButton
                      className={styles.monitorToggleButton}
                      monitored={movie.monitored}
                      isSaving={isSettingMovieMonitored}
                      size={40}
                      onPress={handleMonitorToggle}
                    />
                  </div>

                  <div className={styles.title}>{movie.title}</div>
                </div>

                <div className={styles.seriesNavigationButtons}>
                  {previousMovie ? (
                    <IconButton
                      className={styles.seriesNavigationButton}
                      name={icons.ARROW_LEFT}
                      size={30}
                      title={previousMovie.title}
                      aria-label={previousMovie.title}
                      to={`/movies/${previousMovie.id}`}
                    />
                  ) : null}

                  {nextMovie ? (
                    <IconButton
                      className={styles.seriesNavigationButton}
                      name={icons.ARROW_RIGHT}
                      size={30}
                      title={nextMovie.title}
                      aria-label={nextMovie.title}
                      to={`/movies/${nextMovie.id}`}
                    />
                  ) : null}
                </div>
              </div>

              <div className={styles.details}>
                <div>
                  {movie.runtime ? (
                    <span className={styles.runtime}>
                      {translate('SeriesDetailsRuntime', {
                        runtime: movie.runtime,
                      })}
                    </span>
                  ) : null}

                  {movie.genres.length ? (
                    <span className={styles.genres}>
                      {movie.genres.join(', ')}
                    </span>
                  ) : null}

                  {movie.year ? <span>{movie.year}</span> : null}
                </div>
              </div>

              <div>
                <Label className={styles.detailsLabel} size={sizes.LARGE}>
                  <div>
                    <Icon name={icons.FOLDER} size={17} />
                    <span className={styles.path}>{movie.path}</span>
                  </div>
                </Label>

                <Tooltip
                  accessibleLabel={translate('SizeOnDisk')}
                  anchor={
                    <Label className={styles.detailsLabel} size={sizes.LARGE}>
                      <div>
                        <Icon name={icons.DRIVE} size={17} />
                        <span className={styles.sizeOnDisk}>
                          {formatBytes(movie.sizeOnDisk)}
                        </span>
                      </div>
                    </Label>
                  }
                  tooltip={<span>{fileCountText}</span>}
                  kind={kinds.INVERSE}
                  position={tooltipPositions.BOTTOM}
                />

                <Label
                  className={styles.detailsLabel}
                  title={translate('QualityProfile')}
                  size={sizes.LARGE}
                >
                  <div>
                    <Icon name={icons.PROFILE} size={17} />
                    <span className={styles.qualityProfileName}>
                      {qualityProfile?.name ?? '-'}
                    </span>
                  </div>
                </Label>

                <Label className={styles.detailsLabel} size={sizes.LARGE}>
                  <div>
                    <Icon
                      name={
                        movie.monitored ? icons.MONITORED : icons.UNMONITORED
                      }
                      size={17}
                    />
                    <span className={styles.qualityProfileName}>
                      {movie.monitored
                        ? translate('Monitored')
                        : translate('Unmonitored')}
                    </span>
                  </div>
                </Label>

                <SourceBadge
                  provider={movie.metadataSource === 'imdb' ? 'imdb' : 'tmdb'}
                  purpose="metadata"
                />

                {artworkAttribution ? (
                  <SourceBadge
                    provider={artworkAttribution.provider}
                    purpose="artwork"
                    detail={artworkAttribution.detail}
                  />
                ) : null}

                <Tooltip
                  anchor={
                    <Label className={styles.detailsLabel} size={sizes.LARGE}>
                      <div>
                        <Icon name={icons.EXTERNAL_LINK} size={17} />
                        <span className={styles.links}>
                          {translate('Links')}
                        </span>
                      </div>
                    </Label>
                  }
                  tooltip={
                    <div>
                      {externalLinks.map((link) => (
                        <div key={link.name}>
                          <Link to={link.url} target="_blank">
                            {link.name}
                          </Link>
                        </div>
                      ))}
                    </div>
                  }
                  kind={kinds.INVERSE}
                  position={tooltipPositions.BOTTOM}
                />

                {movie.tags.length ? (
                  <Tooltip
                    anchor={
                      <Label className={styles.detailsLabel} size={sizes.LARGE}>
                        <Icon name={icons.TAGS} size={17} />
                        <span className={styles.tags}>{translate('Tags')}</span>
                      </Label>
                    }
                    tooltip={<MovieTagList tags={movie.tags} />}
                    kind={kinds.INVERSE}
                    position={tooltipPositions.BOTTOM}
                  />
                ) : null}

                <Label
                  className={styles.seriesProgressLabel}
                  size={sizes.LARGE}
                  kind={fileCount ? kinds.SUCCESS : kinds.WARNING}
                >
                  {fileCount ? '1 / 1' : '0 / 1'}
                </Label>
              </div>

              <div className={styles.overview}>{movie.overview}</div>
            </div>
          </div>
        </div>

        <div className={styles.contentContainer}>
          {refreshMovieError || rescanError ? (
            <Alert kind={kinds.DANGER}>
              Movie metadata refresh or file scan failed. Check logs and retry.
            </Alert>
          ) : null}

          {areFilesFetching && !areFilesFetched ? <LoadingIndicator /> : null}

          {!areFilesFetching && filesError ? (
            <Alert kind={kinds.DANGER}>{translate('MovieLoadError')}</Alert>
          ) : null}

          {areFilesFetched && !filesError && movieFiles.length
            ? movieFiles.map((file) => (
                <MovieDetailsFile key={file.id} file={file} />
              ))
            : null}

          {areFilesFetched && !filesError && !movieFiles.length ? (
            <Alert kind={kinds.WARNING}>{translate('NoMovieFiles')}</Alert>
          ) : null}

          <MovieDetailsMetadata movie={movie} />
        </div>

        <MovieReleaseSearchModal
          movie={movie}
          isOpen={isInteractiveSearchOpen}
          onModalClose={handleInteractiveSearchClose}
        />

        <MovieRenameModal
          movie={movie}
          isOpen={isRenameOpen}
          onModalClose={handleRenameClose}
        />

        <MovieManualImportModal
          movie={movie}
          isOpen={isManualImportOpen}
          onModalClose={handleManualImportClose}
        />

        <MovieMoveModal
          movie={movie}
          isOpen={isMoveOpen}
          onModalClose={handleMoveClose}
        />

        <MovieManageFilesModal
          movie={movie}
          isOpen={isManageFilesOpen}
          onModalClose={handleManageFilesClose}
        />

        <MovieHistoryModal
          movieId={movie.id}
          isOpen={isHistoryOpen}
          onModalClose={handleHistoryClose}
        />

        <MovieFixMatchModal
          movie={movie}
          isOpen={isFixMatchOpen}
          onModalClose={handleFixMatchClose}
        />

        <MovieEditModal
          movie={movie}
          isOpen={isEditOpen}
          onModalClose={handleEditClose}
        />

        <MovieDeleteModal
          movie={movie}
          isOpen={isDeleteOpen}
          onModalClose={handleDeleteClose}
        />
      </PageContentBody>
    </PageContent>
  );
}

export default MovieDetailsPage;
