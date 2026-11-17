import { HTML5toTouch } from 'rdndmb-html5-to-touch';
import React from 'react';
import { DndProvider } from 'react-dnd-multi-backend';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import MovieReleaseProfiles from 'Movie/Profiles/Release/MovieReleaseProfiles';
import MovieTagApiProvider from 'Movie/Tags/MovieTagApiProvider';
import { CustomFormatApiProvider } from 'Settings/CustomFormats/CustomFormats/CustomFormatApiContext';
import { IndexerApiProvider } from 'Settings/Indexers/IndexerApiContext';
import { DelayProfileApiProvider } from 'Settings/Profiles/Delay/DelayProfileApiContext';
import DelayProfiles from 'Settings/Profiles/Delay/DelayProfiles';
import { QualityProfileApiProvider } from 'Settings/Profiles/Quality/QualityProfileApiContext';
import QualityProfiles from 'Settings/Profiles/Quality/QualityProfiles';
import SettingsToolbar from 'Settings/SettingsToolbar';
import translate from 'Utilities/String/translate';

function MovieProfilesSettingsPage() {
  return (
    <MovieTagApiProvider>
      <IndexerApiProvider path="/movie/indexer" apiRoot={MOVIE_API_ROOT}>
        <QualityProfileApiProvider
          apiRoot={MOVIE_API_ROOT}
          path="/movie/qualityprofile"
          domain="movie"
        >
          <CustomFormatApiProvider
            apiRoot={MOVIE_API_ROOT}
            path="/movie/customformat"
          >
            <DelayProfileApiProvider
              apiRoot={MOVIE_API_ROOT}
              path="/movie/delayprofile"
              domain="movie"
            >
              <PageContent title={translate('Profiles')}>
                <SettingsToolbar showSave={false} />

                <PageContentBody>
                  <DndProvider options={HTML5toTouch}>
                    <QualityProfiles />
                    <DelayProfiles />
                    <MovieReleaseProfiles />
                  </DndProvider>
                </PageContentBody>
              </PageContent>
            </DelayProfileApiProvider>
          </CustomFormatApiProvider>
        </QualityProfileApiProvider>
      </IndexerApiProvider>
    </MovieTagApiProvider>
  );
}

export default MovieProfilesSettingsPage;
