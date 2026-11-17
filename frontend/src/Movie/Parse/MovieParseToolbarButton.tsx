import React, { useCallback, useState } from 'react';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import { icons } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import MovieParseModal from './MovieParseModal';

function MovieParseToolbarButton() {
  const [isOpen, setIsOpen] = useState(false);

  const onPress = useCallback(() => {
    setIsOpen(true);
  }, []);

  const onClose = useCallback(() => {
    setIsOpen(false);
  }, []);

  return (
    <>
      <PageToolbarButton
        label={translate('TestParsing')}
        iconName={icons.PARSE}
        onPress={onPress}
      />
      <MovieParseModal isOpen={isOpen} onModalClose={onClose} />
    </>
  );
}

export default MovieParseToolbarButton;
