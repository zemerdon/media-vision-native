import React, { useCallback } from 'react';
import Icon from 'Components/Icon';
import Link from 'Components/Link/Link';
import { icons } from 'Helpers/Props';
import getSeriesLookupSourceDescription from 'Series/getSeriesLookupSourceDescription';
import Series from 'Series/Series';
import useExistingSeries, {
  getSeriesIdentityKey,
} from 'Series/useExistingSeries';
import ImportSeriesTitle from './ImportSeriesTitle';
import styles from './ImportSeriesSearchResult.css';

interface ImportSeriesSearchResultProps {
  series: Series;
  onPress: (identityKey: string) => void;
}

function ImportSeriesSearchResult({
  series,
  onPress,
}: ImportSeriesSearchResultProps) {
  const {
    metadataSource,
    imdbId,
    tvdbId,
    tmdbId,
    title,
    year,
    network,
    ratings,
    previewActors,
  } = series;
  const isExistingSeries = useExistingSeries(series);
  const identityKey = getSeriesIdentityKey(series);

  const handlePress = useCallback(() => {
    if (identityKey) {
      onPress(identityKey);
    }
  }, [identityKey, onPress]);

  let externalUrl: string | undefined = undefined;

  if (metadataSource === 'imdb' && imdbId) {
    externalUrl = `https://www.imdb.com/title/${imdbId}`;
  } else if (metadataSource === 'tvdb' && tvdbId > 0) {
    externalUrl = `https://www.thetvdb.com/?tab=series&id=${tvdbId}`;
  } else if (metadataSource === 'tmdb' && tmdbId > 0) {
    externalUrl = `https://www.themoviedb.org/tv/${tmdbId}`;
  }

  return (
    <div className={styles.container}>
      <Link className={styles.series} onPress={handlePress}>
        <ImportSeriesTitle
          title={title}
          year={year}
          network={network}
          isExistingSeries={isExistingSeries}
        />
        {metadataSource === 'imdb' && ratings?.value > 0 ? (
          <span style={{ marginLeft: 8 }}>
            {`IMDb ${ratings.value.toFixed(1)}/10`}
          </span>
        ) : null}
        {previewActors?.length ? (
          <span style={{ marginLeft: 8, opacity: 0.85 }}>
            {` · ${previewActors.slice(0, 3).join(', ')}`}
          </span>
        ) : null}
        <span style={{ marginLeft: 8, opacity: 0.8 }}>
          {getSeriesLookupSourceDescription(series)}
        </span>
      </Link>

      {externalUrl ? (
        <Link className={styles.tvdbLink} to={externalUrl}>
          <Icon
            className={styles.tvdbLinkIcon}
            name={icons.EXTERNAL_LINK}
            size={16}
          />
        </Link>
      ) : null}
    </div>
  );
}

export default ImportSeriesSearchResult;
