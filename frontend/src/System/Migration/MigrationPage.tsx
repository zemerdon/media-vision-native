import React, { useCallback, useState } from 'react';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import { kinds } from 'Helpers/Props';
import NativeBackupImportModal from 'System/Backup/NativeBackupImportModal';

function MigrationPage() {
  const [source, setSource] = useState<'Sonarr' | 'Radarr' | null>(null);
  const close = useCallback(() => setSource(null), []);
  const openSeries = useCallback(() => setSource('Sonarr'), []);
  const openMovies = useCallback(() => setSource('Radarr'), []);

  return (
    <PageContent title="Migration">
      <PageContentBody>
        <h2>Import Sonarr or Radarr backup</h2>
        <p>
          Use the ZIP downloaded from the source application's System → Backup
          page. Media Vision validates the database and previews supported
          records before anything changes.
        </p>
        <Alert kind={kinds.INFO}>
          Series and Movies stay independent. A Sonarr backup can only replace
          Series; a Radarr backup can only replace Movies. Media files are not
          moved or deleted.
        </Alert>
        <div
          style={{
            display: 'flex',
            flexWrap: 'wrap',
            alignItems: 'center',
            gap: 12,
            marginTop: 18,
            marginBottom: 24,
          }}
        >
          <Button kind={kinds.PRIMARY} onPress={openSeries}>
            Import Sonarr ZIP into Series
          </Button>
          <Button kind={kinds.PRIMARY} onPress={openMovies}>
            Import Radarr ZIP into Movies
          </Button>
        </div>
        <h3>Supported migration choices</h3>
        <p>
          Library matches, monitoring, root folders, quality profiles, quality
          definitions and custom formats are one interdependent bundle and must
          transfer together to preserve references. Provider credentials and
          supported manager configuration are optional.
        </p>
        <p>
          A Media Vision backup is created before confirmed replacement. This is
          not a merge. Browser-local filters and unsupported settings are
          excluded.
        </p>
      </PageContentBody>
      {source ? (
        <NativeBackupImportModal
          isOpen={true}
          sourceManager={source}
          onModalClose={close}
        />
      ) : null}
    </PageContent>
  );
}

export default MigrationPage;
