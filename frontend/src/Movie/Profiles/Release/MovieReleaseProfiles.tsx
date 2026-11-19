import React, { useCallback, useState } from 'react';
import Card from 'Components/Card';
import FieldSet from 'Components/FieldSet';
import Icon from 'Components/Icon';
import PageSectionContent from 'Components/Page/PageSectionContent';
import { icons } from 'Helpers/Props';
import { useIndexersData } from 'Settings/Indexers/useIndexers';
import styles from 'Settings/Profiles/Release/ReleaseProfiles.css';
import { useTagList } from 'Tags/useTags';
import translate from 'Utilities/String/translate';
import EditMovieReleaseProfileModal from './EditMovieReleaseProfileModal';
import MovieReleaseProfileItem from './MovieReleaseProfileItem';
import { useMovieReleaseProfiles } from './useMovieReleaseProfiles';

function MovieReleaseProfiles() {
  const { data, isFetching, isFetched, error } = useMovieReleaseProfiles();
  const tagList = useTagList();
  const indexerList = useIndexersData();
  const [isAddOpen, setIsAddOpen] = useState(false);

  const handleOpen = useCallback(() => {
    setIsAddOpen(true);
  }, []);

  const handleClose = useCallback(() => {
    setIsAddOpen(false);
  }, []);

  return (
    <FieldSet legend={translate('ReleaseProfiles')}>
      <PageSectionContent
        errorMessage={translate('ReleaseProfilesLoadError')}
        isFetching={isFetching}
        isPopulated={isFetched}
        error={error}
      >
        <div className={styles.releaseProfiles}>
          <Card
            className={styles.addReleaseProfile}
            aria-label={translate('AddReleaseProfile')}
            onPress={handleOpen}
          >
            <div className={styles.center}>
              <Icon name={icons.ADD} size={45} />
            </div>
          </Card>

          {data.map((item) => (
            <MovieReleaseProfileItem
              key={item.id}
              {...item}
              tagList={tagList}
              indexerList={indexerList}
            />
          ))}
        </div>

        <EditMovieReleaseProfileModal
          isOpen={isAddOpen}
          onModalClose={handleClose}
        />
      </PageSectionContent>
    </FieldSet>
  );
}

export default MovieReleaseProfiles;
