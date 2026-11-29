import React from 'react';
import { Navigate, Route } from 'react-router-dom';
import Blocklist from 'Activity/Blocklist/Blocklist';
import History from 'Activity/History/History';
import Queue from 'Activity/Queue/Queue';
import AddNewMovie from 'AddMovie/AddNewMovie';
import AddNewSeries from 'AddSeries/AddNewSeries/AddNewSeries';
import ImportSeriesPage from 'AddSeries/ImportSeries/ImportSeriesPage';
import SeriesImdbTitleReviewPage from 'AddSeries/ImportSeries/SeriesImdbTitleReviewPage';
import SeriesTvdbArtworkTitleReviewPage from 'AddSeries/ImportSeries/SeriesTvdbArtworkTitleReviewPage';
import NotFound from 'Components/NotFound';
import MovieBlocklistPage from 'Movie/Activity/MovieBlocklistPage';
import MovieHistoryPage from 'Movie/Activity/MovieHistoryPage';
import MovieQueuePage from 'Movie/Activity/MovieQueuePage';
import MovieCollectionsPage from 'Movie/Collections/MovieCollectionsPage';
import MovieDetailsPage from 'Movie/Details/MovieDetailsPage';
import MovieDiscoverPage from 'Movie/Discover/MovieDiscoverPage';
import MovieLibraryImportPage from 'Movie/Import/MovieLibraryImportPage';
import MovieIndex from 'Movie/Index/MovieIndex';
import MovieImdbTitleReviewPage from 'Movie/Metadata/MovieImdbTitleReviewPage';
import MovieMetadataSettingsPage from 'Movie/Metadata/MovieMetadataSettingsPage';
import MovieMetadataSourceSettingsPage from 'Movie/Metadata/MovieMetadataSourceSettingsPage';
import MovieTmdbArtworkTitleReviewPage from 'Movie/Metadata/MovieTmdbArtworkTitleReviewPage';
import MovieCustomFormatSettingsPage from 'Movie/QualitySettings/MovieCustomFormatSettingsPage';
import MovieProfilesSettingsPage from 'Movie/QualitySettings/MovieProfilesSettingsPage';
import MovieQualitySettingsPage from 'Movie/QualitySettings/MovieQualitySettingsPage';
import MovieDownloadClientSettingsPage from 'Movie/Settings/MovieDownloadClientSettingsPage';
import MovieIndexerSettingsPage from 'Movie/Settings/MovieIndexerSettingsPage';
import MovieMediaManagementSettingsPage from 'Movie/Settings/MovieMediaManagementSettingsPage';
import MovieStatisticsPage from 'Movie/Statistics/MovieStatisticsPage';
import MovieTagSettingsPage from 'Movie/Tags/MovieTagSettingsPage';
import MovieCutoffUnmetPage from 'Movie/Wanted/MovieCutoffUnmetPage';
import MovieMissingPage from 'Movie/Wanted/MovieMissingPage';
import MvApiPage from 'MvApi/MvApiPage';
import LibraryOptimizePage from 'Optimization/LibraryOptimizePage';
import SeriesDetailsPage from 'Series/Details/SeriesDetailsPage';
import SeriesIndex from 'Series/Index/SeriesIndex';
import CustomFormatSettingsPage from 'Settings/CustomFormats/CustomFormatSettingsPage';
import DownloadClientSettings from 'Settings/DownloadClients/DownloadClientSettings';
import IndexerSettings from 'Settings/Indexers/IndexerSettings';
import MediaManagement from 'Settings/MediaManagement/MediaManagement';
import MetadataSettings from 'Settings/Metadata/MetadataSettings';
import MetadataSourceSettings from 'Settings/MetadataSource/MetadataSourceSettings';
import Profiles from 'Settings/Profiles/Profiles';
import Quality from 'Settings/Quality/Quality';
import Settings from 'Settings/Settings';
import TagSettings from 'Settings/Tags/TagSettings';
import UISettings from 'Settings/UI/UISettings';
import Statistics from 'Statistics/Statistics';
import SystemAbout from 'System/About/SystemAbout';
import ApplicationSettings from 'System/Application/ApplicationSettings';
import Backups from 'System/Backup/Backups';
import LogsTable from 'System/Events/LogsTable';
import Logs from 'System/Logs/Logs';
import Status from 'System/Status/Status';
import Tasks from 'System/Tasks/Tasks';
import Updates from 'System/Updates/Updates';
import CutoffUnmet from 'Wanted/CutoffUnmet/CutoffUnmet';
import Missing from 'Wanted/Missing/Missing';

export function appRouteElements() {
  return (
    <>
      {/*
        Series
      */}

      <Route path="/" element={<SeriesIndex />} />

      <Route path="/add/new" element={<AddNewSeries />} />

      <Route path="/add/import/*" element={<ImportSeriesPage />} />
      <Route
        path="/series/titles/imdb"
        element={<SeriesImdbTitleReviewPage />}
      />
      <Route
        path="/series/titles/tvdb"
        element={<SeriesTvdbArtworkTitleReviewPage />}
      />
      <Route
        path="/series/optimize"
        element={<LibraryOptimizePage manager="series" />}
      />

      <Route
        path="/serieseditor"
        element={<Navigate to="/" replace={true} />}
      />

      <Route path="/seasonpass" element={<Navigate to="/" replace={true} />} />

      <Route path="/series/:titleSlug" element={<SeriesDetailsPage />} />

      <Route path="/series/statistics" element={<Statistics />} />

      {/*
        Movies
      */}

      <Route path="/movies" element={<MovieIndex />} />
      <Route path="/movies/collections" element={<MovieCollectionsPage />} />
      <Route path="/movies/discover" element={<MovieDiscoverPage />} />
      <Route path="/movies/:movieId" element={<MovieDetailsPage />} />

      <Route path="/movies/import/*" element={<MovieLibraryImportPage />} />
      <Route
        path="/movies/titles/imdb"
        element={<MovieImdbTitleReviewPage />}
      />
      <Route
        path="/movies/titles/tmdb"
        element={<MovieTmdbArtworkTitleReviewPage />}
      />
      <Route
        path="/movies/optimize"
        element={<LibraryOptimizePage manager="movie" />}
      />

      <Route path="/movies/statistics" element={<MovieStatisticsPage />} />

      <Route
        path="/movies/activity"
        element={<Navigate to="/movies/activity/queue" replace={true} />}
      />
      <Route path="/movies/activity/queue" element={<MovieQueuePage />} />
      <Route path="/movies/activity/history" element={<MovieHistoryPage />} />
      <Route
        path="/movies/activity/blocklist"
        element={<MovieBlocklistPage />}
      />
      <Route
        path="/movies/wanted"
        element={<Navigate to="/movies/wanted/missing" replace={true} />}
      />
      <Route path="/movies/wanted/missing" element={<MovieMissingPage />} />
      <Route
        path="/movies/wanted/cutoffunmet"
        element={<MovieCutoffUnmetPage />}
      />

      <Route path="/movies/add" element={<AddNewMovie />} />

      {/*
        Series-owned activity and settings
      */}

      <Route
        path="/series/activity"
        element={<Navigate to="/series/activity/queue" replace={true} />}
      />

      <Route path="/series/activity/history" element={<History />} />
      <Route path="/series/activity/queue" element={<Queue />} />
      <Route path="/series/activity/blocklist" element={<Blocklist />} />

      <Route
        path="/series/wanted"
        element={<Navigate to="/series/wanted/missing" replace={true} />}
      />

      <Route path="/series/wanted/missing" element={<Missing />} />
      <Route path="/series/wanted/cutoffunmet" element={<CutoffUnmet />} />

      <Route
        path="/series/settings"
        element={
          <Navigate to="/series/settings/mediamanagement" replace={true} />
        }
      />
      <Route
        path="/series/settings/mediamanagement"
        element={<MediaManagement />}
      />
      <Route path="/series/settings/profiles" element={<Profiles />} />
      <Route path="/series/settings/quality" element={<Quality />} />
      <Route
        path="/series/settings/customformats"
        element={<CustomFormatSettingsPage />}
      />
      <Route path="/series/settings/indexers" element={<IndexerSettings />} />
      <Route
        path="/series/settings/downloadclients"
        element={<DownloadClientSettings />}
      />
      <Route
        path="/series/settings/importlists"
        element={<Navigate to="/series/settings/indexers" replace={true} />}
      />
      <Route
        path="/series/settings/connect"
        element={<Navigate to="/series/settings/indexers" replace={true} />}
      />
      <Route path="/series/settings/metadata" element={<MetadataSettings />} />
      <Route
        path="/series/settings/metadatasource"
        element={<MetadataSourceSettings />}
      />
      <Route path="/series/settings/tags" element={<TagSettings />} />
      <Route
        path="/series/settings/general"
        element={<Navigate to="/system/application" replace={true} />}
      />

      {/*
        Movie-owned settings
      */}

      <Route
        path="/movies/settings"
        element={
          <Navigate to="/movies/settings/mediamanagement" replace={true} />
        }
      />
      <Route
        path="/movies/settings/mediamanagement"
        element={<MovieMediaManagementSettingsPage />}
      />
      <Route
        path="/movies/settings/profiles"
        element={<MovieProfilesSettingsPage />}
      />
      <Route
        path="/movies/settings/quality"
        element={<MovieQualitySettingsPage />}
      />
      <Route
        path="/movies/settings/customformats"
        element={<MovieCustomFormatSettingsPage />}
      />
      <Route
        path="/movies/settings/indexers"
        element={<MovieIndexerSettingsPage />}
      />
      <Route
        path="/movies/settings/downloadclients"
        element={<MovieDownloadClientSettingsPage />}
      />
      <Route
        path="/movies/settings/importlists"
        element={<Navigate to="/movies/settings/indexers" replace={true} />}
      />
      <Route
        path="/movies/settings/connect"
        element={<Navigate to="/movies/settings/indexers" replace={true} />}
      />
      <Route
        path="/movies/settings/metadata"
        element={<MovieMetadataSettingsPage />}
      />
      <Route
        path="/movies/settings/metadatasource"
        element={<MovieMetadataSourceSettingsPage />}
      />
      <Route path="/movies/settings/tags" element={<MovieTagSettingsPage />} />

      {/*
        Global UI settings
      */}

      <Route path="/settings" element={<Settings />} />
      <Route path="/settings/ui" element={<UISettings />} />

      {/*
        Compatibility redirects for inherited routes
      */}

      <Route
        path="/statistics"
        element={<Navigate to="/series/statistics" replace={true} />}
      />

      <Route
        path="/activity/history"
        element={<Navigate to="/series/activity/history" replace={true} />}
      />
      <Route
        path="/activity/queue"
        element={<Navigate to="/series/activity/queue" replace={true} />}
      />
      <Route
        path="/activity/blocklist"
        element={<Navigate to="/series/activity/blocklist" replace={true} />}
      />
      <Route
        path="/wanted/missing"
        element={<Navigate to="/series/wanted/missing" replace={true} />}
      />
      <Route
        path="/wanted/cutoffunmet"
        element={<Navigate to="/series/wanted/cutoffunmet" replace={true} />}
      />

      <Route
        path="/settings/mediamanagement"
        element={
          <Navigate to="/series/settings/mediamanagement" replace={true} />
        }
      />
      <Route
        path="/settings/profiles"
        element={<Navigate to="/series/settings/profiles" replace={true} />}
      />
      <Route
        path="/settings/quality"
        element={<Navigate to="/series/settings/quality" replace={true} />}
      />
      <Route
        path="/settings/customformats"
        element={
          <Navigate to="/series/settings/customformats" replace={true} />
        }
      />
      <Route
        path="/settings/indexers"
        element={<Navigate to="/series/settings/indexers" replace={true} />}
      />
      <Route
        path="/settings/downloadclients"
        element={
          <Navigate to="/series/settings/downloadclients" replace={true} />
        }
      />
      <Route
        path="/settings/importlists"
        element={<Navigate to="/series/settings/indexers" replace={true} />}
      />
      <Route
        path="/settings/connect"
        element={<Navigate to="/series/settings/indexers" replace={true} />}
      />
      <Route
        path="/settings/metadata"
        element={<Navigate to="/series/settings/metadata" replace={true} />}
      />
      <Route
        path="/settings/metadatasource"
        element={
          <Navigate to="/series/settings/metadatasource" replace={true} />
        }
      />
      <Route
        path="/settings/tags"
        element={<Navigate to="/series/settings/tags" replace={true} />}
      />
      <Route
        path="/settings/general"
        element={<Navigate to="/system/application" replace={true} />}
      />
      <Route
        path="/settings/moviequality"
        element={<Navigate to="/movies/settings/quality" replace={true} />}
      />

      <Route
        path="/diagnostics"
        element={<Navigate to="/system/logs/files" replace={true} />}
      />

      {/*
        Independent MV API administration
      */}

      <Route
        path="/mvapi"
        element={<Navigate to="/mvapi/overview" replace={true} />}
      />
      <Route
        path="/mvapi/connection"
        element={<Navigate to="/mvapi/overview" replace={true} />}
      />
      <Route path="/mvapi/overview" element={<MvApiPage view="overview" />} />
      <Route path="/mvapi/keys" element={<MvApiPage view="keys" />} />
      <Route path="/mvapi/database" element={<MvApiPage view="database" />} />
      <Route path="/mvapi/activity" element={<MvApiPage view="activity" />} />
      <Route path="/mvapi/artwork" element={<MvApiPage view="artwork" />} />

      {/*
        System
      */}

      <Route path="/system/application" element={<ApplicationSettings />} />

      <Route path="/system/status" element={<Status />} />

      <Route path="/system/tasks" element={<Tasks />} />

      <Route path="/system/backup" element={<Backups />} />

      <Route
        path="/system/migration"
        element={<Navigate to="/add/import" replace={true} />}
      />

      <Route path="/system/updates" element={<Updates />} />

      <Route path="/system/events" element={<LogsTable />} />

      <Route path="/system/logs/files/*" element={<Logs />} />

      <Route path="/system/about" element={<SystemAbout />} />

      {/*
        Not Found
      */}

      <Route path="*" element={<NotFound />} />
    </>
  );
}
