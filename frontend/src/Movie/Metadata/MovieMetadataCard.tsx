import React, { useCallback, useMemo, useState } from 'react';
import Card from 'Components/Card';
import Label from 'Components/Label';
import { kinds } from 'Helpers/Props';
import styles from 'Settings/Metadata/Metadata/Metadata.css';
import Field from 'typings/Field';
import translate from 'Utilities/String/translate';
import EditMovieMetadataModal from './EditMovieMetadataModal';
import { MovieMetadataModel } from './useMovieMetadata';

function MovieMetadataCard({ id, name, enable, fields }: MovieMetadataModel) {
  const [isEditOpen, setIsEditOpen] = useState(false);

  const { metadataFields, imageFields } = useMemo(() => {
    return fields.reduce<{ metadataFields: Field[]; imageFields: Field[] }>(
      (acc, field) => {
        if (field.section === 'metadata') {
          acc.metadataFields.push(field);
        } else {
          acc.imageFields.push(field);
        }

        return acc;
      },
      { metadataFields: [], imageFields: [] }
    );
  }, [fields]);

  const handleOpenPress = useCallback(() => {
    setIsEditOpen(true);
  }, []);

  const handleModalClose = useCallback(() => {
    setIsEditOpen(false);
  }, []);

  return (
    <Card
      className={styles.metadata}
      overlayContent={true}
      aria-label={translate('MetadataName', { name })}
      onPress={handleOpenPress}
    >
      <div className={styles.name}>{name}</div>

      <div>
        {enable ? (
          <Label kind={kinds.SUCCESS}>{translate('Enabled')}</Label>
        ) : (
          <Label kind={kinds.DISABLED} outline={true}>
            {translate('Disabled')}
          </Label>
        )}
      </div>

      {enable && metadataFields.length ? (
        <div>
          <div className={styles.section}>{translate('Metadata')}</div>

          {metadataFields.map((field) =>
            field.value ? (
              <Label key={field.label} kind={kinds.SUCCESS}>
                {field.label}
              </Label>
            ) : null
          )}
        </div>
      ) : null}

      {enable && imageFields.length ? (
        <div>
          <div className={styles.section}>{translate('Images')}</div>

          {imageFields.map((field) =>
            field.value ? (
              <Label key={field.label} kind={kinds.SUCCESS}>
                {field.label}
              </Label>
            ) : null
          )}
        </div>
      ) : null}

      <EditMovieMetadataModal
        id={id}
        isOpen={isEditOpen}
        onModalClose={handleModalClose}
      />
    </Card>
  );
}

export default MovieMetadataCard;
