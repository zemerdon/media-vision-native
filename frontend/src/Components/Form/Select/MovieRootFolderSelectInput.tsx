import React, { useCallback, useEffect, useMemo } from 'react';
import { useMovieRootFolders } from 'Movie/RootFolder/useMovieRootFolders';
import { EnhancedSelectInputChanged } from 'typings/inputs';
import sortByProp from 'Utilities/Array/sortByProp';
import EnhancedSelectInput, {
  EnhancedSelectInputProps,
  EnhancedSelectInputValue,
} from './EnhancedSelectInput';

export interface MovieRootFolderSelectInputProps
  extends Omit<
    EnhancedSelectInputProps<EnhancedSelectInputValue<string>, string>,
    'values'
  > {
  name: string;
}

function MovieRootFolderSelectInput({
  name,
  value,
  onChange,
  ...otherProps
}: MovieRootFolderSelectInputProps) {
  const { data: rootFolders } = useMovieRootFolders();

  const values = useMemo(
    () =>
      [...rootFolders].sort(sortByProp('path')).map((rootFolder) => ({
        key: rootFolder.path,
        value: rootFolder.path,
      })),
    [rootFolders]
  );

  const handleChange = useCallback(
    ({ value: newValue }: EnhancedSelectInputChanged<string>) => {
      onChange({ name, value: newValue });
    },
    [name, onChange]
  );

  useEffect(() => {
    if (
      values.length > 0 &&
      (!value || !values.some((option) => option.key === value))
    ) {
      onChange({ name, value: values[0].key });
    }
  }, [name, onChange, value, values]);

  return (
    <EnhancedSelectInput
      {...otherProps}
      name={name}
      value={value}
      values={values}
      onChange={handleChange}
    />
  );
}

export default MovieRootFolderSelectInput;
