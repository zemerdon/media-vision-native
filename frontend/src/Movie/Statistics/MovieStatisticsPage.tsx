import React, { useMemo } from 'react';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import { kinds } from 'Helpers/Props';
import BarChart, { BarChartItem } from 'Statistics/Charts/BarChart';
import DoughnutChart, {
  DoughnutChartItem,
} from 'Statistics/Charts/DoughnutChart';
import styles from 'Statistics/Statistics.css';
import StatisticsSummary, { SummaryItem } from 'Statistics/StatisticsSummary';
import useChartColors from 'Statistics/useChartColors';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import { useMovieStatistics } from './useMovieStatistics';

function MovieStatisticsPage() {
  const colors = useChartColors();
  const { data, isLoading, error } = useMovieStatistics();

  const summaryItems = useMemo<SummaryItem[]>(() => {
    if (!data) {
      return [];
    }

    const averageSizePerMovieFile = data.movieFileCount
      ? data.sizeOnDisk / data.movieFileCount
      : 0;

    return [
      {
        label: translate('Movies'),
        value: data.movieCount.toLocaleString(),
        secondary: `${data.monitoredMovieCount.toLocaleString()} ${translate(
          'Monitored'
        )} · ${data.downloadedMovieCount.toLocaleString()} ${translate(
          'Downloaded'
        )}`,
      },
      {
        label: translate('MovieFiles'),
        value: data.movieFileCount.toLocaleString(),
      },
      {
        label: translate('MissingMovies'),
        value: data.missingMovieCount.toLocaleString(),
      },
      {
        label: translate('SizeOnDisk'),
        value: formatBytes(data.sizeOnDisk),
        secondary: `${formatBytes(averageSizePerMovieFile)} ${translate(
          'AverageSizePerMovieFile'
        )}`,
      },
    ];
  }, [data]);

  const fileStatusItems = useMemo<DoughnutChartItem[]>(() => {
    if (!data) {
      return [];
    }

    const unmonitoredWithoutFile = Math.max(
      0,
      data.movieCount - data.downloadedMovieCount - data.missingMovieCount
    );

    return [
      {
        label: translate('Downloaded'),
        value: data.downloadedMovieCount,
        color: colors.successColor,
      },
      {
        label: translate('Missing'),
        value: data.missingMovieCount,
        color: colors.dangerColor,
      },
      {
        label: translate('Unmonitored'),
        value: unmonitoredWithoutFile,
        color: colors.grayColor,
      },
    ];
  }, [colors, data]);

  const qualityProfileItems = useMemo<BarChartItem[]>(() => {
    if (!data) {
      return [];
    }

    return data.qualityProfileStatistics.map((profile) => ({
      label: profile.name,
      value: profile.movieCount,
      tooltipLines: [
        `${translate(
          'MovieFiles'
        )}: ${profile.movieFileCount.toLocaleString()}`,
        `${translate('SizeOnDisk')}: ${formatBytes(profile.sizeOnDisk)}`,
      ],
    }));
  }, [data]);

  const qualityItems = useMemo<BarChartItem[]>(() => {
    if (!data) {
      return [];
    }

    return data.qualityStatistics.map((quality) => ({
      label: quality.quality.name,
      value: quality.movieFileCount,
      tooltipLines: [
        `${translate('SizeOnDisk')}: ${formatBytes(quality.sizeOnDisk)}`,
      ],
    }));
  }, [data]);

  const tagItems = useMemo<BarChartItem[]>(() => {
    if (!data) {
      return [];
    }

    return data.tagStatistics.map((tag) => ({
      label: tag.label,
      value: tag.movieCount,
      tooltipLines: [
        `${translate('MovieFiles')}: ${tag.movieFileCount.toLocaleString()}`,
        `${translate('SizeOnDisk')}: ${formatBytes(tag.sizeOnDisk)}`,
      ],
    }));
  }, [data]);

  return (
    <PageContent title={translate('Statistics')}>
      <PageContentBody>
        {isLoading ? <LoadingIndicator /> : null}

        {!isLoading && error ? (
          <Alert kind={kinds.DANGER}>{translate('StatisticsLoadError')}</Alert>
        ) : null}

        {!isLoading && !error && data ? (
          <div className={styles.chartsContainer}>
            <StatisticsSummary items={summaryItems} />

            <div className={styles.charts}>
              <DoughnutChart
                title={translate('MoviesByFileStatus')}
                items={fileStatusItems}
              />
            </div>

            <div className={styles.charts}>
              <BarChart
                title={translate('QualityProfiles')}
                items={qualityProfileItems}
              />

              <BarChart
                title={translate('MovieQualities')}
                items={qualityItems}
              />

              {tagItems.length ? (
                <BarChart title={translate('MovieTags')} items={tagItems} />
              ) : null}
            </div>
          </div>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default MovieStatisticsPage;
