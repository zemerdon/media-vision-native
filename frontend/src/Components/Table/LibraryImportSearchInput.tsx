import React from 'react';
import TextInput, { TextInputProps } from 'Components/Form/TextInput';

// A search term is always editable text, never a lookup verdict.
export default function LibraryImportSearchInput(props: TextInputProps) {
  return <TextInput {...props} />;
}
