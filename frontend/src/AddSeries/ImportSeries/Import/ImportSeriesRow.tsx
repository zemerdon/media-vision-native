import React, { useCallback } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import FormInputGroup from 'Components/Form/FormInputGroup';
import VirtualTableRowCell from 'Components/Table/Cells/VirtualTableRowCell';
import VirtualTableSelectCell from 'Components/Table/Cells/VirtualTableSelectCell';
import { inputTypes } from 'Helpers/Props';
import { InputChanged } from 'typings/inputs';
import { SelectStateInputProps } from 'typings/props';
import {
  ImportSeriesItem,
  UnamppedFolderItem,
  updateImportSeriesItem,
  useImportSeriesItem,
} from './importSeriesStore';
import ImportSeriesSelectSeries from './SelectSeries/ImportSeriesSelectSeries';
import styles from './ImportSeriesRow.css';

interface ImportSeriesRowProps {
  unmappedFolder: UnamppedFolderItem;
}

function ImportSeriesRow({ unmappedFolder }: ImportSeriesRowProps) {
  const id = unmappedFolder.id;

  const item = useImportSeriesItem(unmappedFolder.id);

  const {
    relativePath,
    seasonNumbers = [],
    seasonFolderYearConflict,
    seasonFolderTitleConflict,
    seasonFolderTitleHints = [],
    strictSelectedSeries,
    hasSearched,
    name,
    monitor,
    qualityProfileId,
    seasonFolder,
    seriesType,
  } = item ?? {};

  const verifiedLabels =
    hasSearched &&
    !item?.lookupHasUnresolvedIdentityConflict &&
    strictSelectedSeries?.lookupVerifiedImportFolder === name &&
    !!strictSelectedSeries?.lookupVerifiedImportFolder &&
    item?.selectedSeries === strictSelectedSeries;

  let seasonLabelPrefix = 'Unverified season label: ';

  if (verifiedLabels) {
    seasonLabelPrefix = 'Verified season aliases: ';
  } else if (
    item?.lookupDecisionReason === 'physical_title_variation_unverified' &&
    item.selectedSeries
  ) {
    seasonLabelPrefix = 'Suggested title variation: ';
  }

  const { useIsDisabled, useIsSelected, toggleSelected } =
    useSelect<ImportSeriesItem>();
  const isSelected = useIsSelected(id);
  const isDisabled = useIsDisabled(id);

  const handleInputChange = useCallback(
    ({ name, value }: InputChanged) => {
      updateImportSeriesItem({ id, [name]: value });
    },
    [id]
  );

  const handleSelectedChange = useCallback(
    ({ id, value, shiftKey }: SelectStateInputProps<string>) => {
      toggleSelected({
        id,
        isSelected: value,
        shiftKey,
      });
    },
    [toggleSelected]
  );

  return (
    <>
      <VirtualTableSelectCell<string>
        inputClassName={styles.selectInput}
        id={id}
        isSelected={isSelected}
        isDisabled={isDisabled}
        onSelectedChange={handleSelectedChange}
      />

      <VirtualTableRowCell className={styles.folder}>
        <div className={styles.folderContent}>
          <div className={styles.folderTitle} title={relativePath}>
            {relativePath}
          </div>
          {seasonNumbers.length ? (
            <div
              title={
                seasonFolderTitleConflict
                  ? seasonFolderTitleHints.join(' · ')
                  : undefined
              }
              style={{
                fontSize: 11,
                lineHeight: '14px',
                opacity: 0.75,
                marginTop: 1,
                maxWidth: '100%',
                overflow: 'hidden',
                textOverflow: 'ellipsis',
                whiteSpace: 'nowrap',
              }}
            >
              {seasonFolderTitleConflict && seasonFolderTitleHints.length ? (
                <>
                  {seasonLabelPrefix}
                  {seasonFolderTitleHints.join(' · ')}
                  {' · '}
                  {seasonNumbers.length} observed season folders
                </>
              ) : (
                <>
                  {seasonNumbers.length} season{' '}
                  {seasonNumbers.length === 1 ? 'folder' : 'folders'}
                  {seasonFolderYearConflict || seasonFolderTitleConflict
                    ? ' · Directory labels conflict — manual review'
                    : ''}
                </>
              )}
            </div>
          ) : null}
        </div>
      </VirtualTableRowCell>

      <ImportSeriesSelectSeries id={id} onInputChange={handleInputChange} />

      <VirtualTableRowCell className={styles.monitor}>
        <FormInputGroup
          type={inputTypes.MONITOR_EPISODES_SELECT}
          name="monitor"
          value={monitor}
          onChange={handleInputChange}
        />
      </VirtualTableRowCell>

      <VirtualTableRowCell className={styles.qualityProfile}>
        <FormInputGroup
          type={inputTypes.QUALITY_PROFILE_SELECT}
          name="qualityProfileId"
          value={qualityProfileId}
          onChange={handleInputChange}
        />
      </VirtualTableRowCell>

      <VirtualTableRowCell className={styles.seriesType}>
        <FormInputGroup
          type={inputTypes.SERIES_TYPE_SELECT}
          name="seriesType"
          value={seriesType}
          onChange={handleInputChange}
        />
      </VirtualTableRowCell>

      <VirtualTableRowCell className={styles.seasonFolder}>
        <FormInputGroup
          type={inputTypes.CHECK}
          name="seasonFolder"
          value={seasonFolder}
          onChange={handleInputChange}
        />
      </VirtualTableRowCell>
    </>
  );
}

export default ImportSeriesRow;
