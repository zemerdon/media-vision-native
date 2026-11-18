export interface MovieQueueStatusMessage {
  title: string;
  messages: string[];
}

export interface MovieQueueItem {
  statusMessages?: MovieQueueStatusMessage[];
  id: number;
  isPending?: boolean;
  pendingReason?: string;
  movieId: number;
  movieTitle: string;
  movieYear: number;
  imdbId: string;
  title: string;
  downloadId: string;
  category: string;
  protocol: string;
  downloadClient: string;
  downloadClientHasPostImportCategory: boolean;
  indexer: string;
  status: string;
  trackedDownloadStatus: string;
  state: string;
  size: number;
  sizeLeft: number;
  timeLeft?: string;
  outputPath: string;
  added?: string;
}

export interface MovieHistoryItem {
  id: number;
  movieId: number;
  sourceTitle: string;
  date: string;
  downloadId: string;
  eventType: string;
  data: Record<string, string>;
  downloadClientId: number;
  indexerId: number;
}

export interface MovieBlocklistItem {
  id: number;
  movieId: number;
  movieTitle: string;
  movieYear: number;
  downloadId: string;
  sourceTitle: string;
  date: string;
  publishedDate?: string;
  size?: number;
  protocol: string;
  indexer: string;
  message: string;
  source: string;
  torrentInfoHash?: string;
  releaseSource: string;
}
