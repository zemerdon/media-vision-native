import ModelBase from 'App/ModelBase';
import { InteractiveImportCommandOptions } from 'InteractiveImport/InteractiveImport';
import Language from 'Language/Language';
import { QualityModel } from 'Quality/Quality';

export type CommandStatus =
  | 'queued'
  | 'started'
  | 'completed'
  | 'failed'
  | 'aborted'
  | 'cancelled'
  | 'orphaned';

export type CommandResult = 'unknown' | 'successful' | 'unsuccessful';
export type CommandPriority = 'low' | 'normal' | 'high';

// Base command body with common properties
export interface BaseCommandBody {
  sendUpdatesToClient: boolean;
  updateScheduledTask: boolean;
  completionMessage: string;
  requiresDiskAccess: boolean;
  isExclusive: boolean;
  isLongRunning: boolean;
  name: string;
  lastExecutionTime: string;
  lastStartTime: string;
  trigger: string;
  suppressMessages: boolean;
}

// Specific command body interfaces
export interface SeriesCommandBody extends BaseCommandBody {
  seriesId: number;
}

export interface MultipleSeriesCommandBody extends BaseCommandBody {
  seriesIds: number[];
}

export interface MovieCommandBody extends BaseCommandBody {
  movieId?: number;
  movieIds?: number[];
}

export interface SeasonCommandBody extends BaseCommandBody {
  seriesId: number;
  seasonNumber: number;
}

export interface EpisodeCommandBody extends BaseCommandBody {
  episodeIds: number[];
}

export interface SeriesEpisodeCommandBody extends BaseCommandBody {
  seriesId: number;
  episodeIds: number[];
}

export interface RenameFilesCommandBody extends BaseCommandBody {
  seriesId: number;
  files: number[];
}

export interface MoveSeriesCommandBody extends BaseCommandBody {
  seriesId: number;
  destinationPath: string;
}

export interface MoveMovieCommandBody extends BaseCommandBody {
  movieId: number;
  destinationRootFolderId: number;
}

export interface ManualImportCommandBody extends BaseCommandBody {
  files: Array<{
    path: string;
    seriesId: number;
    episodeIds: number[];
    quality: Record<string, unknown>;
    language: Record<string, unknown>;
    releaseGroup?: string;
  }>;
}

export interface MovieManualImportCommandFile {
  path: string;
  folderName?: string;
  movieId: number;
  quality: QualityModel;
  languages: Language[];
  releaseGroup?: string;
  edition?: string;
  indexerFlags: number;
  downloadId?: string;
}

export interface MovieManualImportCommandBody extends BaseCommandBody {
  files: MovieManualImportCommandFile[];
  importMode: 'auto' | 'move' | 'copy';
}

export type CommandBody =
  | SeriesCommandBody
  | MultipleSeriesCommandBody
  | MovieCommandBody
  | SeasonCommandBody
  | EpisodeCommandBody
  | SeriesEpisodeCommandBody
  | RenameFilesCommandBody
  | MoveSeriesCommandBody
  | MoveMovieCommandBody
  | ManualImportCommandBody
  | MovieManualImportCommandBody
  | BaseCommandBody;

// Simplified interface for creating new commands
export interface NewCommandBody {
  name: string;
  priority?: CommandPriority;
  seriesId?: number;
  seriesIds?: number[];
  seasonNumber?: number;
  episodeIds?: number[];
  files?:
    | number[]
    | InteractiveImportCommandOptions[]
    | MovieManualImportCommandFile[];
  destinationPath?: string;
  destinationRootFolderId?: number;
  [key: string]: string | number | boolean | number[] | object | undefined;
}

export interface CommandBodyMap {
  RefreshSeries: SeriesCommandBody | MultipleSeriesCommandBody;
  SeriesSearch: SeriesCommandBody;
  SeasonSearch: SeasonCommandBody;
  EpisodeSearch: EpisodeCommandBody | SeriesEpisodeCommandBody;
  MissingEpisodeSearch: BaseCommandBody;
  CutoffUnmetEpisodeSearch: BaseCommandBody;
  RenameFiles: RenameFilesCommandBody;
  RenameSeries: MultipleSeriesCommandBody;
  MoveSeries: MoveSeriesCommandBody;
  MoveMovie: MoveMovieCommandBody;
  ManualImport: ManualImportCommandBody;
  MovieManualImport: MovieManualImportCommandBody;
  DownloadedEpisodesScan: SeriesCommandBody | BaseCommandBody;
  RssSync: BaseCommandBody;
  MovieRssSync: BaseCommandBody;
  MovieSearch: MovieCommandBody;
  ApplicationUpdate: BaseCommandBody;
  Backup: BaseCommandBody;
  ClearBlocklist: BaseCommandBody;
  ClearLog: BaseCommandBody;
  DeleteLogFiles: BaseCommandBody;
  DeleteUpdateLogFiles: BaseCommandBody;
  RefreshMonitoredDownloads: BaseCommandBody;
  ResetApiKey: BaseCommandBody;
  ResetMovieQualityDefinitions: BaseCommandBody;
  ResetQualityDefinitions: BaseCommandBody;
}

export type CommandBodyForName<T extends keyof CommandBodyMap> =
  CommandBodyMap[T];

interface Command extends ModelBase {
  name: string;
  commandName: string;
  message: string;
  exception?: string;
  body: CommandBody;
  priority: CommandPriority;
  status: CommandStatus;
  result: CommandResult;
  queued: string;
  started: string;
  ended: string;
  duration: string;
  trigger: string;
  stateChangeTime: string;
  sendUpdatesToClient: boolean;
  updateScheduledTask: boolean;
  lastExecutionTime: string;
}

export default Command;
