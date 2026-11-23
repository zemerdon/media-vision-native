import React, { useCallback } from 'react';
import Label from 'Components/Label';
import Button from 'Components/Link/Button';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableRow from 'Components/Table/TableRow';
import { kinds } from 'Helpers/Props';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import MovieRelease from './MovieRelease';

interface MovieReleaseRowProps {
  release: MovieRelease;
  isGrabbing: boolean;
  isGrabbed: boolean;
  onGrab: (release: MovieRelease) => void;
  onOverrideGrab: (release: MovieRelease) => void;
}

function MovieReleaseRow({
  release,
  isGrabbing,
  isGrabbed,
  onGrab,
  onOverrideGrab,
}: MovieReleaseRowProps) {
  const handleGrab = useCallback(() => {
    onGrab(release);
  }, [onGrab, release]);

  const handleOverrideGrab = useCallback(() => {
    onOverrideGrab(release);
  }, [onOverrideGrab, release]);

  const isRejected = !release.downloadAllowed;
  const canOverride = isRejected && release.overrideAllowed;

  return (
    <TableRow>
      <TableRowCell>{release.title}</TableRowCell>
      <TableRowCell>{release.indexer || '-'}</TableRowCell>
      <TableRowCell>{release.quality?.quality?.name ?? '-'}</TableRowCell>
      <TableRowCell>{formatBytes(release.size)}</TableRowCell>
      <TableRowCell>{release.customFormatScore}</TableRowCell>
      <TableRowCell>
        <Label kind={release.downloadAllowed ? kinds.SUCCESS : kinds.DANGER}>
          {release.downloadAllowed
            ? translate('Allowed')
            : translate('Rejected')}
        </Label>
      </TableRowCell>
      <TableRowCell>
        {release.rejections.length ? release.rejections.join('; ') : '-'}
        {isRejected && !release.overrideAllowed && release.overrideBlockReason
          ? ' — Override blocked: ' + release.overrideBlockReason
          : ''}
      </TableRowCell>
      <TableRowCell>
        <Button
          kind={canOverride ? kinds.WARNING : kinds.PRIMARY}
          isDisabled={isGrabbing || isGrabbed || (isRejected && !canOverride)}
          onPress={isRejected ? handleOverrideGrab : handleGrab}
          title={
            isRejected
              ? release.overrideBlockReason ||
                'Download immediately, bypassing preference rejections; import validation still applies'
              : undefined
          }
        >
          {isGrabbed
            ? translate('Grabbed')
            : isRejected
              ? canOverride
                ? 'Override & Download'
                : 'Unsafe to override'
              : translate('Grab')}
        </Button>
      </TableRowCell>
    </TableRow>
  );
}

export default MovieReleaseRow;
