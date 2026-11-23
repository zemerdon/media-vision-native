import React from 'react';
import Icon from 'Components/Icon';
import Label from 'Components/Label';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import { icons, sizes } from 'Helpers/Props';
import { MovieFile } from 'Movie/Files/useMovieFileActions';
import styles from 'Series/Details/SeriesDetailsSeason.css';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';

const columns: Column[] = [
  { name: 'sourceTitle', label: () => 'Release filename', isVisible: true },
  { name: 'path', label: () => translate('Path'), isVisible: true },
  { name: 'quality', label: () => translate('Quality'), isVisible: true },
  { name: 'edition', label: () => translate('Edition'), isVisible: true },
  {
    name: 'releaseGroup',
    label: () => translate('ReleaseGroup'),
    isVisible: true,
  },
  { name: 'size', label: () => translate('Size'), isVisible: true },
  { name: 'dateAdded', label: () => translate('DateAdded'), isVisible: true },
];

interface Props {
  file: MovieFile;
}

function MovieDetailsFile({ file }: Props) {
  return (
    <div className={styles.season}>
      <div className={styles.header}>
        <div className={styles.left}>
          <Icon name={icons.EPISODE_FILE} size={24} />

          <div className={styles.seasonInfo}>
            <div className={styles.seasonNumber}>{translate('MovieFile')}</div>
          </div>

          <div className={styles.seasonStats}>
            <Label className={styles.seasonStatsLabel} size={sizes.LARGE}>
              {formatBytes(file.size)}
            </Label>
          </div>
        </div>
      </div>

      <div className={styles.episodes}>
        <Table columns={columns}>
          <TableBody>
            <TableRow>
              <TableRowCell>
                {file.sourceTitle || file.originalFilePath || '-'}
              </TableRowCell>
              <TableRowCell>{file.relativePath}</TableRowCell>
              <TableRowCell>{file.quality?.quality?.name ?? '-'}</TableRowCell>
              <TableRowCell>{file.edition || '-'}</TableRowCell>
              <TableRowCell>{file.releaseGroup || '-'}</TableRowCell>
              <TableRowCell>{formatBytes(file.size)}</TableRowCell>
              <TableRowCell>
                {file.dateAdded
                  ? new Date(file.dateAdded).toLocaleString()
                  : '-'}
              </TableRowCell>
            </TableRow>
          </TableBody>
        </Table>
      </div>
    </div>
  );
}

export default MovieDetailsFile;
