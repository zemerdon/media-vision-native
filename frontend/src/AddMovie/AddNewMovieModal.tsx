import React from 'react';
import Modal from 'Components/Modal/Modal';
import Movie from 'Movie/Movie';
import AddNewMovieModalContent from './AddNewMovieModalContent';

interface Props {
  isOpen: boolean;
  movie: Movie;
  onModalClose: () => void;
}

function AddNewMovieModal({ isOpen, movie, onModalClose }: Props) {
  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <AddNewMovieModalContent movie={movie} onModalClose={onModalClose} />
    </Modal>
  );
}

export default AddNewMovieModal;
