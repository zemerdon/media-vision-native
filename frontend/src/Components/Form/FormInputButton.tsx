import classNames from 'classnames';
import React from 'react';
import { IconName } from 'Components/Icon';
import Button, { ButtonProps } from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import { kinds } from 'Helpers/Props';
import styles from './FormInputButton.css';

import 'Components/NeonAction.css';

export interface FormInputButtonProps extends ButtonProps {
  canSpin?: boolean;
  isLastButton?: boolean;
  isHelpButton?: boolean;
  isSpinning?: boolean;
  spinnerIcon?: IconName;
}

function FormInputButton({
  className = styles.button,
  canSpin = false,
  isLastButton = true,
  isHelpButton = false,
  isSpinning = false,
  kind = kinds.PRIMARY,
  ...otherProps
}: FormInputButtonProps) {
  const buttonClassName = classNames(
    className,
    !isLastButton && styles.middleButton,
    isHelpButton && 'mv-neon-action mv-neon-help'
  );

  if (canSpin) {
    return (
      <SpinnerButton
        className={buttonClassName}
        kind={kind}
        isSpinning={isSpinning}
        {...otherProps}
      />
    );
  }

  return <Button className={buttonClassName} kind={kind} {...otherProps} />;
}

export default FormInputButton;
