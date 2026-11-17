import React, { useCallback } from 'react';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import { inputTypes } from 'Helpers/Props';
import {
  setMovieTableOptions,
  useMovieTableOptions,
} from 'Movie/movieOptionsStore';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';

function MovieIndexTableOptions() {
  const { showPosters, showSearchAction } = useMovieTableOptions();

  const onChange = useCallback(({ name, value }: InputChanged<boolean>) => {
    setMovieTableOptions({ [name]: value });
  }, []);

  return (
    <>
      <FormGroup>
        <FormLabel>{translate('Posters')}</FormLabel>
        <FormInputGroup
          type={inputTypes.CHECK}
          name="showPosters"
          value={showPosters}
          onChange={onChange}
        />
      </FormGroup>
      <FormGroup>
        <FormLabel>{translate('ShowSearch')}</FormLabel>
        <FormInputGroup
          type={inputTypes.CHECK}
          name="showSearchAction"
          value={showSearchAction}
          onChange={onChange}
        />
      </FormGroup>
    </>
  );
}

export default MovieIndexTableOptions;
