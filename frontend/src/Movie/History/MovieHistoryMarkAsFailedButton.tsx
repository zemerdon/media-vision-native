import React, { useCallback, useState } from 'react';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import { icons, kinds } from 'Helpers/Props';
import { useMarkMovieHistoryAsFailed } from 'Movie/Activity/useMovieActivity';
import translate from 'Utilities/String/translate';

interface Props {
  id: number;
  sourceTitle: string;
}

function MovieHistoryMarkAsFailedButton({ id, sourceTitle }: Props) {
  const [isConfirmOpen, setIsConfirmOpen] = useState(false);
  const { markMovieHistoryAsFailed, isMarkingMovieHistoryAsFailed } =
    useMarkMovieHistoryAsFailed(id);

  const handlePress = useCallback(() => {
    setIsConfirmOpen(true);
  }, []);

  const handleConfirm = useCallback(() => {
    markMovieHistoryAsFailed();
    setIsConfirmOpen(false);
  }, [markMovieHistoryAsFailed]);

  const handleClose = useCallback(() => {
    setIsConfirmOpen(false);
  }, []);

  return (
    <>
      <SpinnerIconButton
        title={translate('MarkAsFailed')}
        aria-label={translate('MarkAsFailed')}
        name={icons.REMOVE}
        isSpinning={isMarkingMovieHistoryAsFailed}
        onPress={handlePress}
      />

      <ConfirmModal
        isOpen={isConfirmOpen}
        kind={kinds.DANGER}
        title={translate('MarkAsFailed')}
        message={translate('MarkAsFailedConfirmation', { sourceTitle })}
        confirmLabel={translate('MarkAsFailed')}
        onConfirm={handleConfirm}
        onCancel={handleClose}
      />
    </>
  );
}

export default MovieHistoryMarkAsFailedButton;
