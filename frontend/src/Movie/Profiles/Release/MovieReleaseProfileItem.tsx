import React, { useCallback, useState } from 'react';
import Card from 'Components/Card';
import Label from 'Components/Label';
import MiddleTruncate from 'Components/MiddleTruncate';
import TagList from 'Components/TagList';
import { kinds } from 'Helpers/Props';
import { IndexerModel } from 'Settings/Indexers/useIndexers';
import ProfileCopyButton from 'Settings/Profiles/ProfileCopyButton';
import styles from 'Settings/Profiles/Release/ReleaseProfileItem.css';
import { Tag } from 'Tags/useTags';
import translate from 'Utilities/String/translate';
import EditMovieReleaseProfileModal from './EditMovieReleaseProfileModal';
import { MovieReleaseProfileModel } from './useMovieReleaseProfiles';

interface Props extends MovieReleaseProfileModel {
  tagList: ReadonlyArray<Tag>;
  indexerList: ReadonlyArray<IndexerModel>;
}

function MovieReleaseProfileItem({
  id,
  name,
  enabled,
  required,
  ignored,
  indexerId,
  tags,
  tagList,
  indexerList,
}: Props) {
  const [isEditOpen, setIsEditOpen] = useState(false);

  const handleOpen = useCallback(() => {
    setIsEditOpen(true);
  }, []);

  const handleClose = useCallback(() => {
    setIsEditOpen(false);
  }, []);

  const indexer = indexerList.find((item) => item.id === indexerId);

  return (
    <Card
      className={styles.releaseProfile}
      overlayContent={true}
      aria-label={translate('EditReleaseProfileName', {
        name: name ?? id,
      })}
      onPress={handleOpen}
    >
      {name ? <div className={styles.name}>{name}</div> : null}
      <ProfileCopyButton id={id} source="movie" kind="release" />

      <div>
        {required.map((term) => (
          <Label key={term} className={styles.label} kind={kinds.SUCCESS}>
            <MiddleTruncate text={term} />
          </Label>
        ))}
      </div>

      <div>
        {ignored.map((term) => (
          <Label key={term} className={styles.label} kind={kinds.DANGER}>
            <MiddleTruncate text={term} />
          </Label>
        ))}
      </div>

      <TagList tags={tags} tagList={tagList} />

      <div>
        {enabled ? null : (
          <Label kind={kinds.DISABLED} outline={true}>
            {translate('Disabled')}
          </Label>
        )}

        {indexer ? (
          <Label kind={kinds.INFO} outline={true}>
            {indexer.name}
          </Label>
        ) : null}
      </div>

      <EditMovieReleaseProfileModal
        id={id}
        isOpen={isEditOpen}
        onModalClose={handleClose}
      />
    </Card>
  );
}

export default MovieReleaseProfileItem;
