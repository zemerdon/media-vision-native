import ModelBase from 'App/ModelBase';

export type MovieMetadataSource = 'imdb' | 'tmdb';
export type MovieStatus =
  | 'tba'
  | 'announced'
  | 'inCinemas'
  | 'released'
  | 'deleted';
export type MovieAvailability = 'announced' | 'inCinemas' | 'released';

export interface MovieImage {
  coverType: string;
  url: string;
  remoteUrl: string;
}

export interface MovieAlternateTitle {
  ordering: number;
  title: string;
  region?: string | null;
  language?: string | null;
  types?: string | null;
  attributes?: string | null;
  isOriginalTitle?: boolean | null;
}

export interface MovieCollectionSummary {
  title: string;
  tmdbId: number;
}

interface Movie extends ModelBase {
  imdbId: string;
  tmdbId: number;
  metadataSource: MovieMetadataSource;
  lookupSource?: MovieMetadataSource | null;
  lookupVerifiedTmdbYear?: number | null;
  lookupVerifiedTmdbId?: number | null;
  lookupPremiere?: string | null;
  title: string;
  originalTitle: string;
  cleanTitle: string;
  sortTitle: string;
  year: number;
  runtime: number;
  overview: string;
  studio?: string | null;
  originalLanguage?: string | null;
  keywords: string[];
  certification?: string | null;
  imdbRating?: number | null;
  previewActors?: string[] | null;
  imdbVotes?: number | null;
  collectionId: number;
  collection?: MovieCollectionSummary | null;
  status: MovieStatus;
  minimumAvailability: MovieAvailability;
  inCinemas?: string;
  physicalRelease?: string;
  digitalRelease?: string;
  genres: string[];
  images: MovieImage[];
  alternateTitles: MovieAlternateTitle[];
  monitored: boolean;
  path: string;
  rootFolderId: number;
  qualityProfileId: number;
  tags: number[];
  rootFolderPath: string;
  added: string;
  lastInfoSync?: string;
  movieFileCount: number;
  sizeOnDisk: number;
}

export default Movie;
