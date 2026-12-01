import { QualityModel } from 'Quality/Quality';

export type MovieReleaseProtocol = 'usenet' | 'torrent';

interface MovieRelease {
  guid: string;
  title: string;
  size: number;
  indexerId: number;
  indexer: string;
  imdbId: string;
  publishDate: string;
  downloadUrl: string;
  infoUrl: string;
  protocol: MovieReleaseProtocol;
  parsedMovieTitle: string;
  parsedYear: number;
  quality: QualityModel;
  releaseGroup: string;
  matchType: string;
  mappedMovieId: number;
  downloadClientId?: number;
  downloadAllowed: boolean;
  overrideAllowed: boolean;
  overrideBlockReason?: string;
  customFormatScore: number;
  customFormatIds: number[];
  rejections: string[];
}

export default MovieRelease;
