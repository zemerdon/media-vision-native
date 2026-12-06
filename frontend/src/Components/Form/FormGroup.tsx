import classNames from 'classnames';
import React, {
  Children,
  ComponentPropsWithoutRef,
  ReactNode,
  useId,
} from 'react';
import { Size } from 'Helpers/Props/sizes';
import FormInputGroup from './FormInputGroup';
import FormLabel from './FormLabel';
import styles from './FormGroup.css';

interface FormGroupProps extends ComponentPropsWithoutRef<'div'> {
  className?: string;
  children: ReactNode;
  size?: Extract<Size, keyof typeof styles>;
  advancedSettings?: boolean;
  isAdvanced?: boolean;
}

function FormGroup(props: FormGroupProps) {
  const {
    className = styles.group,
    children,
    size = 'small',
    advancedSettings = false,
    isAdvanced = false,
    ...otherProps
  } = props;

  // Associate the single input and visible label in each form row.
  // A generated id avoids duplicate labels across independently rendered
  // Series and Movies forms with the same setting names.
  const generatedId = useId();
  const fieldElements = Children.toArray(children);
  const label = fieldElements.find(
    (child): child is React.ReactElement<{ name?: string }> =>
      React.isValidElement(child) && child.type === FormLabel
  );
  const pairedInputCount = fieldElements.filter(
    (child) => React.isValidElement(child) && child.type === FormInputGroup
  ).length;
  const fieldId =
    label && pairedInputCount === 1
      ? (label.props as { name?: string }).name ||
        `mv-form-${generatedId.replace(/:/g, '')}`
      : undefined;

  if (!advancedSettings && isAdvanced) {
    return null;
  }

  const childProps = isAdvanced ? { isAdvanced } : {};

  return (
    <div className={classNames(className, styles[size])} {...otherProps}>
      {Children.map(children, (child) => {
        if (!React.isValidElement(child)) {
          return child;
        }

        if (
          fieldId &&
          React.isValidElement<{ name?: string; isAdvanced?: boolean }>(
            child
          ) &&
          child.type === FormLabel
        ) {
          return React.cloneElement(child, { ...childProps, name: fieldId });
        }

        if (
          fieldId &&
          React.isValidElement<{ inputId?: string; isAdvanced?: boolean }>(
            child
          ) &&
          child.type === FormInputGroup
        ) {
          return React.cloneElement(child, { ...childProps, inputId: fieldId });
        }

        return React.cloneElement(child, childProps);
      })}
    </div>
  );
}

export default FormGroup;
