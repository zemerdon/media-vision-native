import { useMemo } from 'react';
import { useMovies } from 'Movie/useMovies';
import useSeries from 'Series/useSeries';
import { useImportListsData } from 'Settings/ImportLists/ImportLists/useImportLists';
import { useQualityProfileApiContext } from './QualityProfileApiContext';

function useQualityProfileInUse(id: number | undefined) {
  const { domain } = useQualityProfileApiContext();
  const { data: series = [] } = useSeries();
  const { data: movies = [] } = useMovies();
  const importLists = useImportListsData();

  return useMemo(() => {
    if (!id) {
      return {
        seriesCount: 0,
        movieCount: 0,
        importListCount: 0,
      };
    }

    if (domain === 'movie') {
      return {
        seriesCount: 0,
        movieCount: movies.filter((movie) => movie.qualityProfileId === id)
          .length,
        importListCount: 0,
      };
    }

    return {
      seriesCount: series.filter((item) => item.qualityProfileId === id).length,
      movieCount: 0,
      importListCount: importLists.filter(
        (list) => list.qualityProfileId === id
      ).length,
    };
  }, [domain, id, importLists, movies, series]);
}

export default useQualityProfileInUse;
