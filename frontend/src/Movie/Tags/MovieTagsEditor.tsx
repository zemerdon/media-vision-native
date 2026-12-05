import React, { useCallback, useState } from 'react';
import FormInputGroup from 'Components/Form/FormInputGroup';
import IconButton from 'Components/Link/IconButton';
import SpinnerErrorButton from 'Components/Link/SpinnerErrorButton';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import TagList from 'Components/TagList';
import { icons, inputTypes, sizes } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import { useUpdateMovieTags } from 'Movie/useMovies';
import { useTagList } from 'Tags/useTags';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import MovieTagApiProvider from './MovieTagApiProvider';
import styles from './MovieTagsEditor.css';

interface MovieTagsEditorProps {
  movie: Movie;
}

function MovieTagsEditorContent({ movie }: MovieTagsEditorProps) {
  const tagList = useTagList();
  const [isOpen, setIsOpen] = useState(false);
  const [tags, setTags] = useState<number[]>(movie.tags ?? []);
  const { updateMovieTags, isUpdatingMovieTags, updateMovieTagsError } =
    useUpdateMovieTags(movie.id, () => setIsOpen(false));

  const handleOpen = useCallback(() => {
    setTags(movie.tags ?? []);
    setIsOpen(true);
  }, [movie.tags]);

  const handleClose = useCallback(() => {
    setIsOpen(false);
  }, []);

  const handleTagsChange = useCallback(({ value }: InputChanged<number[]>) => {
    setTags(value);
  }, []);

  const handleSave = useCallback(() => {
    updateMovieTags(tags);
  }, [tags, updateMovieTags]);

  return (
    <>
      <div className={styles.container}>
        <TagList tags={movie.tags ?? []} tagList={tagList} />
        <IconButton
          title={translate('EditTags')}
          aria-label={translate('EditTags')}
          name={icons.EDIT}
          onPress={handleOpen}
        />
      </div>

      <Modal size={sizes.SMALL} isOpen={isOpen} onModalClose={handleClose}>
        <ModalContent onModalClose={handleClose}>
          <ModalHeader>
            {translate('MovieTagsTitle', { title: movie.title })}
          </ModalHeader>
          <ModalBody>
            <FormInputGroup
              type={inputTypes.TAG}
              name="tags"
              value={tags}
              helpText={translate('MovieTagsHelpText')}
              onChange={handleTagsChange}
            />
          </ModalBody>
          <ModalFooter>
            <SpinnerErrorButton
              isSpinning={isUpdatingMovieTags}
              error={updateMovieTagsError}
              onPress={handleSave}
            >
              {translate('Save')}
            </SpinnerErrorButton>
          </ModalFooter>
        </ModalContent>
      </Modal>
    </>
  );
}

function MovieTagsEditor(props: MovieTagsEditorProps) {
  return (
    <MovieTagApiProvider>
      <MovieTagsEditorContent {...props} />
    </MovieTagApiProvider>
  );
}

export default MovieTagsEditor;
