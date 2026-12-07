import React from 'react';
import { Route } from 'react-router-dom';
import Switch from 'Components/Router/Switch';
import NativeBackupImportPage from 'System/Backup/NativeBackupImportModalContent';
import ImportSeries from './Import/ImportSeries';
import ImportSeriesSelectFolder from './SelectFolder/ImportSeriesSelectFolder';
import SeriesIdentityReconciliationPage from './SeriesIdentityReconciliationPage';
import SeriesTvdbAirDateFallbackPage from './SeriesTvdbAirDateFallbackPage';

function ImportSeriesPage() {
  return (
    <Switch>
      <Route index={true} element={<ImportSeriesSelectFolder />} />
      <Route path="reconcile" element={<SeriesIdentityReconciliationPage />} />
      <Route path="tvdb-airdates" element={<SeriesTvdbAirDateFallbackPage />} />
      <Route path="backup" element={<NativeBackupImportPage sourceManager="Sonarr" />} />
      <Route path=":rootFolderId" element={<ImportSeries />} />
    </Switch>
  );
}

export default ImportSeriesPage;
