import React from 'react';
import { Route } from 'react-router-dom';
import Switch from 'Components/Router/Switch';
import MovieFolderAuditPage from './MovieFolderAuditPage';
import MovieImportRoot from './MovieImportRoot';
import MovieImportSelectFolder from './MovieImportSelectFolder';

function MovieLibraryImportPage() {
  return (
    <Switch>
      <Route index={true} element={<MovieImportSelectFolder />} />
      <Route path="folder-audit" element={<MovieFolderAuditPage />} />
      <Route path=":rootFolderId" element={<MovieImportRoot />} />
    </Switch>
  );
}

export default MovieLibraryImportPage;
