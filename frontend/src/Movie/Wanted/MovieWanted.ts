export interface MovieWantedQuality {
  quality?: {
    id: number;
    name: string;
    source?: string;
    resolution?: number;
  };
  revision?: {
    version: number;
    real: number;
    isRepack?: boolean;
  };
}

interface MovieWanted {
  id: number;
  title: string;
  sortTitle: string;
  year: number;
  monitored: boolean;
  qualityProfileId: number;
  movieFileId: number;
  quality?: MovieWantedQuality;
  relativePath?: string;
  size: number;
  customFormatScore: number;
  qualityCutoffNotMet: boolean;
}

export default MovieWanted;
