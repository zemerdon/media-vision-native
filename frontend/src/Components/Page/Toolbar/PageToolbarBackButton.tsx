import React, { useCallback } from 'react';
import { useNavigate } from 'react-router-dom';
import { icons } from 'Helpers/Props';
import PageToolbarButton from './PageToolbarButton';

interface PageToolbarBackButtonProps {
  fallback: string;
  isDisabled?: boolean;
}

// The leftmost toolbar action navigates back within the application, or
// returns directly entered details to the correct independent manager.
function PageToolbarBackButton({ fallback, isDisabled = false }: PageToolbarBackButtonProps) {
  const navigate = useNavigate();
  const handleBack = useCallback(() => {
    const historyIndex = window.history.state?.idx;

    if (typeof historyIndex === 'number' && historyIndex > 0) {
      navigate(-1);
    } else if (window.location.pathname !== fallback) {
      navigate(fallback);
    }
  }, [navigate, fallback]);

  return (
    <PageToolbarButton
      label="Back"
      iconName={icons.ARROW_LEFT}
      isDisabled={isDisabled}
      onPress={handleBack}
    />
  );
}

export default PageToolbarBackButton;
