/* eslint-disable react/jsx-no-bind -- Header controls bind individual column widths. */
import React from 'react';
import SeriesMonitoringOptionsPopoverContent from 'AddSeries/SeriesMonitoringOptionsPopoverContent';
import SeriesTypePopoverContent from 'AddSeries/SeriesTypePopoverContent';
import Icon from 'Components/Icon';
import ColumnWidthControls from 'Components/Table/ColumnWidthControls';
import VirtualTableHeader from 'Components/Table/VirtualTableHeader';
import VirtualTableHeaderCell from 'Components/Table/VirtualTableHeaderCell';
import VirtualTableSelectAllHeaderCell from 'Components/Table/VirtualTableSelectAllHeaderCell';
import Popover from 'Components/Tooltip/Popover';
import { icons, tooltipPositions } from 'Helpers/Props';
import { CheckInputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import styles from './ImportSeriesHeader.css';

interface ImportSeriesHeaderProps {
  allSelected: boolean;
  allUnselected: boolean;
  onSelectAllChange: (change: CheckInputChanged) => void;
  columnWidths: Record<string, number>;
  onColumnCommit: (name: string, width: number) => void;
}

function ImportSeriesHeader({
  allSelected,
  allUnselected,
  onSelectAllChange,
  columnWidths,
  onColumnCommit,
}: ImportSeriesHeaderProps) {
  const label = (name: string, children: React.ReactNode) => (
    <span className={styles.columnLabel}>
      <span className={styles.columnText}>{children}</span>
      <ColumnWidthControls
        name={name}
        width={columnWidths[name]}
        minWidth={80}
        onCommit={(width) => onColumnCommit(name, width)}
      />
    </span>
  );

  return (
    <VirtualTableHeader>
      <VirtualTableSelectAllHeaderCell
        allSelected={allSelected}
        allUnselected={allUnselected}
        onSelectAllChange={onSelectAllChange}
      />

      <VirtualTableHeaderCell className={styles.folder} name="folder">
        {label('folder', translate('Folder'))}
      </VirtualTableHeaderCell>

      <VirtualTableHeaderCell className={styles.search} name="search">
        {label('search', translate('Search'))}
      </VirtualTableHeaderCell>

      <VirtualTableHeaderCell className={styles.match} name="match">
        {label('match', translate('Match'))}
      </VirtualTableHeaderCell>

      <VirtualTableHeaderCell className={styles.monitor} name="monitor">
        {label(
          'monitor',
          <>
            {translate('Monitor')}

            <Popover
              anchor={<Icon className={styles.detailsIcon} name={icons.INFO} />}
              title={translate('MonitoringOptions')}
              body={<SeriesMonitoringOptionsPopoverContent />}
              position={tooltipPositions.RIGHT}
            />
          </>
        )}
      </VirtualTableHeaderCell>

      <VirtualTableHeaderCell
        className={styles.qualityProfile}
        name="qualityProfileId"
      >
        {label('qualityProfileId', translate('QualityProfile'))}
      </VirtualTableHeaderCell>

      <VirtualTableHeaderCell className={styles.seriesType} name="seriesType">
        {label(
          'seriesType',
          <>
            {translate('SeriesType')}

            <Popover
              anchor={<Icon className={styles.detailsIcon} name={icons.INFO} />}
              title={translate('SeriesType')}
              body={<SeriesTypePopoverContent />}
              position={tooltipPositions.RIGHT}
            />
          </>
        )}
      </VirtualTableHeaderCell>

      <VirtualTableHeaderCell
        className={styles.seasonFolder}
        name="seasonFolder"
      >
        {label('seasonFolder', translate('SeasonFolder'))}
      </VirtualTableHeaderCell>
    </VirtualTableHeader>
  );
}

export default ImportSeriesHeader;
