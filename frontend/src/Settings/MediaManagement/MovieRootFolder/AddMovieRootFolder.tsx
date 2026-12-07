import React, { useCallback, useState } from 'react';
import Alert from 'Components/Alert';
import FileBrowserModal from 'Components/FileBrowser/FileBrowserModal';
import Icon from 'Components/Icon';
import 'Components/NeonAction.css';
import { icons, kinds } from 'Helpers/Props';
import { useAddMovieRootFolder } from 'Movie/RootFolder/useMovieRootFolders';
import translate from 'Utilities/String/translate';

function AddMovieRootFolder() {
  const { addMovieRootFolder, isAdding, addError } = useAddMovieRootFolder();
  const [isOpen, setIsOpen] = useState(false);

  const handleAddPress = useCallback(() => {
    setIsOpen(true);
  }, []);

  const handleChange = useCallback(
    ({ value }: { value: string }) => {
      addMovieRootFolder(
        { path: value },
        {
          onSuccess: () => setIsOpen(false),
        }
      );
    },
    [addMovieRootFolder]
  );

  const handleClose = useCallback(() => {
    setIsOpen(false);
  }, []);

  return (
    <>
      {!isAdding && addError ? (
        <Alert kind={kinds.DANGER}>
          {translate('AddMovieRootFolderError')}
        </Alert>
      ) : null}

      <button
        type="button"
        className="mv-neon-action"
        disabled={isAdding}
        onClick={handleAddPress}
      >
        <Icon name={icons.DRIVE} />
        {translate('AddMovieRootFolder')}
      </button>

      <FileBrowserModal
        isOpen={isOpen}
        name="movieRootFolderPath"
        value=""
        onChange={handleChange}
        onModalClose={handleClose}
      />
    </>
  );
}

export default AddMovieRootFolder;
