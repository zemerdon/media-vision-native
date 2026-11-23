import React, { useCallback, useEffect, useMemo } from 'react';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import { EnhancedSelectInputChanged } from 'typings/inputs';
import sortByProp from 'Utilities/Array/sortByProp';
import EnhancedSelectInput, {
  EnhancedSelectInputProps,
  EnhancedSelectInputValue,
} from './EnhancedSelectInput';

export interface MovieQualityProfileSelectInputProps
  extends Omit<
    EnhancedSelectInputProps<EnhancedSelectInputValue<number>, number>,
    'values'
  > {
  name: string;
}

function MovieQualityProfileSelectInput({
  name,
  value,
  onChange,
  ...otherProps
}: MovieQualityProfileSelectInputProps) {
  const { data: qualityProfiles } = useMovieQualityProfiles();

  const values = useMemo(
    () =>
      [...qualityProfiles].sort(sortByProp('name')).map((profile) => ({
        key: profile.id,
        value: profile.name,
      })),
    [qualityProfiles]
  );

  const handleChange = useCallback(
    ({ value: newValue }: EnhancedSelectInputChanged<number>) => {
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

export default MovieQualityProfileSelectInput;
