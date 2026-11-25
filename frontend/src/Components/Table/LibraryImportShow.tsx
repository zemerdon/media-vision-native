import React, { useCallback } from 'react';
import SelectInput from 'Components/Form/SelectInput';
import { InputChanged } from 'typings/inputs';
import {
  LibraryImportFilter,
  libraryImportFilters,
} from './libraryImportFilter';
import styles from './LibraryImportControls.css';

interface Props {
  filter: LibraryImportFilter;
  onChange: (value: LibraryImportFilter) => void;
}

const options = libraryImportFilters.map((item) => ({ ...item }));

export default function LibraryImportShow({ filter, onChange }: Props) {
  const change = useCallback(
    ({ value }: InputChanged<LibraryImportFilter>) => {
      onChange(value);
    },
    [onChange]
  );

  return (
    <label className={styles.bulkField}>
      <div className={styles.label}>Show</div>
      <SelectInput<LibraryImportFilter>
        name="libraryImportShow"
        value={filter}
        values={options}
        onChange={change}
      />
    </label>
  );
}
