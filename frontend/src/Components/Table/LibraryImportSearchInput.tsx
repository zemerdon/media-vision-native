import React, { useCallback, useState } from 'react';
import TextInput, { TextInputProps } from 'Components/Form/TextInput';

interface LibraryImportSearchInputProps extends TextInputProps {
  status?: string;
}

// Display a compact status without replacing the actual lookup term.
// Focusing the field always restores the editable original query.
export default function LibraryImportSearchInput({
  status,
  value,
  ...props
}: LibraryImportSearchInputProps) {
  const [focused, setFocused] = useState(false);
  const handleFocus = useCallback(() => setFocused(true), []);
  const handleBlur = useCallback(() => setFocused(false), []);

  return (
    <TextInput
      {...props}
      value={!focused && status ? status : value}
      hasWarning={Boolean(status)}
      onFocus={handleFocus}
      onBlur={handleBlur}
    />
  );
}
