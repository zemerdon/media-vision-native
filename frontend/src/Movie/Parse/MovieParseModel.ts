import Movie from 'Movie/Movie';
import { QualityModel } from 'Quality/Quality';

export interface MovieParseModel {
  title: string;
  parsedMovieTitle?: string;
  year: number;
  imdbId?: string;
  quality?: QualityModel;
  languages?: { id: number; name: string }[];
  releaseGroup?: string;
  matchType?: string;
  movie?: Movie;
}
