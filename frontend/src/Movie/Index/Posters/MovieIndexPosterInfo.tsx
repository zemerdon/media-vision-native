import React from 'react';
import MovieTagList from 'Movie/Tags/MovieTagList';
import styles from 'Series/Index/Posters/SeriesIndexPosterInfo.css';
import { QualityProfileModel } from 'Settings/Profiles/Quality/useQualityProfiles';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import formatDateTime from 'Utilities/Date/formatDateTime';
import getRelativeDate from 'Utilities/Date/getRelativeDate';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';

interface Props {
  year: number;
  added?: string;
  movieFileCount: number;
  path: string;
  sizeOnDisk: number;
  qualityProfile?: QualityProfileModel;
  showQualityProfile: boolean;
  tags: number[];
  showTags: boolean;
  sortKey: string;
}

function MovieIndexPosterInfo({
  year,
  added,
  movieFileCount,
  path,
  sizeOnDisk,
  qualityProfile,
  showQualityProfile,
  tags,
  showTags,
  sortKey,
}: Props) {
  const { showRelativeDates, shortDateFormat, longDateFormat, timeFormat } =
    useUiSettingsValues();

  if (sortKey === 'year') {
    return (
      <div className={styles.info} title={translate('Year')}>
        {year || '-'}
      </div>
    );
  }

  if (sortKey === 'qualityProfileId' && !showQualityProfile) {
    return (
      <div className={styles.info} title={translate('QualityProfile')}>
        {qualityProfile?.name ?? '-'}
      </div>
    );
  }

  if (sortKey === 'added' && added) {
    return (
      <div
        className={styles.info}
        title={formatDateTime(added, longDateFormat, timeFormat)}
      >
        {translate('Added')}:{' '}
        {getRelativeDate({
          date: added,
          shortDateFormat,
          showRelativeDates,
          timeFormat,
          timeForToday: false,
        })}
      </div>
    );
  }

  if (sortKey === 'movieFileCount') {
    return (
      <div className={styles.info} title={translate('Files')}>
        {translate('Files')}: {movieFileCount}
      </div>
    );
  }

  if (sortKey === 'path') {
    return (
      <div className={styles.info} title={path}>
        {path}
      </div>
    );
  }

  if (sortKey === 'sizeOnDisk') {
    return (
      <div className={styles.info} title={translate('SizeOnDisk')}>
        {formatBytes(sizeOnDisk)}
      </div>
    );
  }

  if (!showTags && sortKey === 'tags' && tags.length) {
    return (
      <div className={styles.tags}>
        <div className={styles.tagsList}>
          <MovieTagList tags={tags} />
        </div>
      </div>
    );
  }

  return null;
}

export default MovieIndexPosterInfo;
