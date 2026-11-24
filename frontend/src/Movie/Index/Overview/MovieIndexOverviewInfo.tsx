import React, { useMemo } from 'react';
import { icons } from 'Helpers/Props';
import styles from 'Series/Index/Overview/SeriesIndexOverviewInfo.css';
import SeriesIndexOverviewInfoRow from 'Series/Index/Overview/SeriesIndexOverviewInfoRow';
import { QualityProfileModel } from 'Settings/Profiles/Quality/useQualityProfiles';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import dimensions from 'Styles/Variables/dimensions';
import formatDateTime from 'Utilities/Date/formatDateTime';
import getRelativeDate from 'Utilities/Date/getRelativeDate';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';

interface Props {
  height: number;
  showMonitored: boolean;
  showQualityProfile: boolean;
  showYear: boolean;
  showAdded: boolean;
  showFileCount: boolean;
  showPath: boolean;
  showSizeOnDisk: boolean;
  monitored: boolean;
  qualityProfile?: QualityProfileModel;
  year: number;
  added?: string;
  movieFileCount: number;
  path: string;
  sizeOnDisk: number;
  sortKey: string;
}

const infoRowHeight = parseInt(dimensions.seriesIndexOverviewInfoRowHeight);

function MovieIndexOverviewInfo(props: Props) {
  const uiSettings = useUiSettingsValues();
  const { showRelativeDates, shortDateFormat, longDateFormat, timeFormat } =
    uiSettings;

  const rows = useMemo(() => {
    return [
      {
        name: 'status',
        visible: props.showMonitored || props.sortKey === 'status',
        row: {
          title: props.monitored
            ? translate('Monitored')
            : translate('Unmonitored'),
          iconName: props.monitored ? icons.MONITORED : icons.UNMONITORED,
          label: props.monitored
            ? translate('Monitored')
            : translate('Unmonitored'),
        },
      },
      {
        name: 'qualityProfileId',
        visible:
          !!props.qualityProfile &&
          (props.showQualityProfile || props.sortKey === 'qualityProfileId'),
        row: {
          title: translate('QualityProfile'),
          iconName: icons.PROFILE,
          label: props.qualityProfile?.name ?? '',
        },
      },
      {
        name: 'year',
        visible: props.showYear || props.sortKey === 'year',
        row: {
          title: translate('Year'),
          iconName: icons.CALENDAR,
          label: props.year ? String(props.year) : '-',
        },
      },
      {
        name: 'added',
        visible:
          !!props.added && (props.showAdded || props.sortKey === 'added'),
        row: {
          title: props.added
            ? formatDateTime(props.added, longDateFormat, timeFormat)
            : '',
          iconName: icons.ADD,
          label: props.added
            ? getRelativeDate({
                date: props.added,
                shortDateFormat,
                showRelativeDates,
                timeFormat,
                timeForToday: true,
              }) ?? ''
            : '',
        },
      },
      {
        name: 'movieFileCount',
        visible: props.showFileCount || props.sortKey === 'movieFileCount',
        row: {
          title: translate('Files'),
          iconName: icons.FILE,
          label: String(props.movieFileCount),
        },
      },
      {
        name: 'path',
        visible: !!props.path && (props.showPath || props.sortKey === 'path'),
        row: {
          title: translate('Path'),
          iconName: icons.FOLDER,
          label: props.path,
        },
      },
      {
        name: 'sizeOnDisk',
        visible: props.showSizeOnDisk || props.sortKey === 'sizeOnDisk',
        row: {
          title: translate('SizeOnDisk'),
          iconName: icons.DRIVE,
          label: formatBytes(props.sizeOnDisk),
        },
      },
    ];
  }, [longDateFormat, props, shortDateFormat, showRelativeDates, timeFormat]);

  let shownRows = 0;
  const maxRows = Math.max(Math.floor(props.height / (infoRowHeight + 4)), 1);

  return (
    <div className={styles.infos}>
      {rows.map(({ name, visible, row }) => {
        if (!visible || shownRows >= maxRows) {
          return null;
        }

        shownRows++;

        return <SeriesIndexOverviewInfoRow key={name} {...row} />;
      })}
    </div>
  );
}

export default MovieIndexOverviewInfo;
