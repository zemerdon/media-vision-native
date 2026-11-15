import { SelectInputOption } from 'Components/Form/SelectInput';
import translate from 'Utilities/String/translate';

export type MovieAvailability = 'announced' | 'inCinemas' | 'released';

export function getMovieAvailabilityOptions(
  includeNoChange = false
): SelectInputOption[] {
  const options: SelectInputOption[] = [
    { key: 'announced', value: translate('Announced') },
    { key: 'inCinemas', value: translate('InCinemas') },
    { key: 'released', value: translate('Released') },
  ];

  if (includeNoChange) {
    options.unshift({ key: 'noChange', value: translate('NoChange') });
  }

  return options;
}
