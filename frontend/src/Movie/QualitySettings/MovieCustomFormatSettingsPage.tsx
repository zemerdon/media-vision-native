import React from 'react';
import { DndProvider } from 'react-dnd';
import { HTML5Backend } from 'react-dnd-html5-backend';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import MovieParseToolbarButton from 'Movie/Parse/MovieParseToolbarButton';
import { CustomFormatApiProvider } from 'Settings/CustomFormats/CustomFormats/CustomFormatApiContext';
import CustomFormats from 'Settings/CustomFormats/CustomFormats/CustomFormats';
import ManageCustomFormatsToolbarButton from 'Settings/CustomFormats/CustomFormats/Manage/ManageCustomFormatsToolbarButton';
import SettingsToolbar from 'Settings/SettingsToolbar';
import translate from 'Utilities/String/translate';

function MovieCustomFormatSettingsPage() {
  return (
    <CustomFormatApiProvider
      apiRoot={MOVIE_API_ROOT}
      path="/movie/customformat"
    >
      <PageContent title={translate('CustomFormatsSettings')}>
        <SettingsToolbar
          showSave={false}
          additionalButtons={
            <>
              <PageToolbarSeparator />

              <MovieParseToolbarButton />

              <ManageCustomFormatsToolbarButton />
            </>
          }
        />

        <PageContentBody>
          <DndProvider backend={HTML5Backend}>
            <CustomFormats />
          </DndProvider>
        </PageContentBody>
      </PageContent>
    </CustomFormatApiProvider>
  );
}

export default MovieCustomFormatSettingsPage;
