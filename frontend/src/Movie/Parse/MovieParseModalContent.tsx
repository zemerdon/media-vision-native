import React, { useCallback, useState } from 'react';
import TextInput from 'Components/Form/TextInput';
import Icon from 'Components/Icon';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import useDebounce from 'Helpers/Hooks/useDebounce';
import { icons } from 'Helpers/Props';
import styles from 'Parse/ParseModalContent.css';
import ParseResultItem from 'Parse/ParseResultItem';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import useMovieParse from './useMovieParse';

interface Props {
  onModalClose: () => void;
}

function MovieParseModalContent({ onModalClose }: Props) {
  const [title, setTitle] = useState('');
  const queryTitle = useDebounce(title, title ? 300 : 0);
  const { isFetching, isLoading, error, data } = useMovieParse(queryTitle);

  const onInputChange = useCallback(({ value }: InputChanged<string>) => {
    setTitle(value);
  }, []);

  const onClearPress = useCallback(() => {
    setTitle('');
  }, []);

  const parsed = !!data.parsedMovieTitle;

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>{translate('TestParsing')}</ModalHeader>
      <ModalBody>
        <div className={styles.inputContainer}>
          <div className={styles.inputIconContainer}>
            <Icon name={icons.PARSE} size={20} />
          </div>

          <TextInput
            className={styles.input}
            name="title"
            value={title}
            placeholder="eg. Movie.Title.2026.1080p.WEB-DL-RlsGroup"
            autoFocus={true}
            onChange={onInputChange}
          />

          <Button className={styles.clearButton} onPress={onClearPress}>
            <Icon name={icons.REMOVE} size={20} />
          </Button>
        </div>

        {isLoading ? <LoadingIndicator /> : null}

        {!isLoading && error ? (
          <div className={styles.message}>
            <div className={styles.helpText}>
              {translate('ParseModalErrorParsing')}
            </div>
            <div>{getErrorMessage(error)}</div>
          </div>
        ) : null}

        {!isLoading && title && !error && !parsed ? (
          <div className={styles.message}>
            {translate('ParseModalUnableToParse')}
          </div>
        ) : null}

        {!isLoading && !error && parsed ? (
          <div>
            <ParseResultItem
              title={translate('ReleaseTitle')}
              data={data.title}
            />
            <ParseResultItem
              title={translate('Title')}
              data={data.parsedMovieTitle ?? '-'}
            />
            <ParseResultItem
              title={translate('Year')}
              data={data.year || '-'}
            />
            <ParseResultItem
              title="IMDb"
              data={data.imdbId || data.movie?.imdbId || '-'}
            />
            <ParseResultItem
              title={translate('Quality')}
              data={data.quality?.quality?.name ?? '-'}
            />
            <ParseResultItem
              title={translate('ReleaseGroup')}
              data={data.releaseGroup ?? '-'}
            />
            <ParseResultItem
              title={translate('Languages')}
              data={
                data.languages?.map((language) => language.name).join(', ') ||
                '-'
              }
            />
            <ParseResultItem
              title={translate('MatchedToMovie')}
              data={data.movie ? data.movie.title : '-'}
            />
          </div>
        ) : null}

        {title ? null : (
          <div className={styles.message}>
            <div className={styles.helpText}>{translate('TestParsing')}</div>
            <div>Test Movie release parsing using the Movie parser.</div>
          </div>
        )}
      </ModalBody>

      <ModalFooter className={styles.modalFooter}>
        <div>
          {isFetching && !isLoading ? (
            <LoadingIndicator className={styles.loading} size={20} />
          ) : null}
        </div>
        <Button onPress={onModalClose}>{translate('Close')}</Button>
      </ModalFooter>
    </ModalContent>
  );
}

export default MovieParseModalContent;
