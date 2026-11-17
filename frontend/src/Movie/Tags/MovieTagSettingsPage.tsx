import React from 'react';
import FieldSet from 'Components/FieldSet';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageSectionContent from 'Components/Page/PageSectionContent';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import SettingsToolbar from 'Settings/SettingsToolbar';
import { AutoTaggingApiProvider } from 'Settings/Tags/AutoTagging/AutoTaggingApiContext';
import AutoTaggings from 'Settings/Tags/AutoTagging/AutoTaggings';
import styles from 'Settings/Tags/Tags.css';
import { useSortedTagList } from 'Tags/useTags';
import translate from 'Utilities/String/translate';
import MovieTagApiProvider from './MovieTagApiProvider';
import MovieTagCard from './MovieTagCard';
import { useMovieTagDetails } from './useMovieTagDetails';

function MovieTagSettingsContent() {
  const tags = useSortedTagList();
  const { isFetching, isFetched, error } = useMovieTagDetails();

  return (
    <PageContent title={translate('Tags')}>
      <SettingsToolbar showSave={false} />

      <PageContentBody>
        <FieldSet legend={translate('Tags')}>
          <PageSectionContent
            error={error}
            errorMessage={translate('TagsLoadError')}
            isFetching={isFetching}
            isPopulated={isFetched}
          >
            <div className={styles.tags}>
              {tags.map((tag) => (
                <MovieTagCard key={tag.id} id={tag.id} label={tag.label} />
              ))}
            </div>
          </PageSectionContent>
        </FieldSet>

        <AutoTaggings />
      </PageContentBody>
    </PageContent>
  );
}

function MovieTagSettingsPage() {
  return (
    <MovieTagApiProvider>
      <AutoTaggingApiProvider
        path="/movie/autotagging"
        apiRoot={MOVIE_API_ROOT}
        domain="movie"
      >
        <MovieTagSettingsContent />
      </AutoTaggingApiProvider>
    </MovieTagApiProvider>
  );
}

export default MovieTagSettingsPage;
