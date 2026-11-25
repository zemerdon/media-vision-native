import React, { useCallback, useState } from 'react';
import FieldSet from 'Components/FieldSet';
import SelectInput from 'Components/Form/SelectInput';
import TextInput from 'Components/Form/TextInput';
import Button from 'Components/Link/Button';
import InlineMarkdown from 'Components/Markdown/InlineMarkdown';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { sizes } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import NamingOption from '../Naming/NamingOption';
import TokenCase from '../Naming/TokenCase';
import TokenSeparator from '../Naming/TokenSeparator';
import { MovieNamingSettingsModel } from './useMovieNamingSettings';
import styles from '../Naming/NamingModal.css';

type MovieNamingField = keyof Pick<
  MovieNamingSettingsModel,
  'standardMovieFormat' | 'movieFolderFormat'
>;

interface Props {
  isOpen: boolean;
  name: MovieNamingField;
  value: string;
  file: boolean;
  onInputChange: ({ name, value }: { name: string; value: string }) => void;
  onModalClose: () => void;
}

const separatorOptions: { key: TokenSeparator; value: string }[] = [
  { key: ' ', value: `${translate('Space')} ( )` },
  { key: '.', value: `${translate('Period')} (.)` },
  { key: '_', value: `${translate('Underscore')} (_)` },
  { key: '-', value: `${translate('Dash')} (-)` },
];

const caseOptions: { key: TokenCase; value: string }[] = [
  { key: 'title', value: translate('DefaultCase') },
  { key: 'lower', value: translate('Lowercase') },
  { key: 'upper', value: translate('Uppercase') },
];

const fileNamePresets = [
  {
    token: '{Movie Title} ({Release Year}) {Quality Full}',
    example: 'The Shawshank Redemption (1994) Bluray-1080p Proper REAL',
  },
  {
    token: '{Movie Title} ({Release Year}) {Edition Tags} {Quality Full}',
    example:
      'The Shawshank Redemption (1994) Open Matte Bluray-1080p Proper REAL',
  },
];

const movieTokens = [
  {
    token: '{Movie Title}',
    example: 'The Shawshank Redemption',
    footNotes: '1',
  },
  {
    token: '{Movie Title:DE}',
    example: 'Titel des Films',
    footNotes: '1',
  },
  {
    token: '{Movie CleanTitle}',
    example: 'theshawshankredemption',
    footNotes: '1',
  },
  {
    token: '{Movie CleanTitle:DE}',
    example: 'Titel des Films',
    footNotes: '1',
  },
  {
    token: '{Movie TitleThe}',
    example: 'Shawshank Redemption, The',
    footNotes: '1',
  },
  {
    token: '{Movie CleanTitleThe}',
    example: 'shawshankredemptionthe',
    footNotes: '1',
  },
  { token: '{Movie TitleFirstCharacter}', example: 'S' },
  { token: '{Movie TitleFirstCharacter:DE}', example: 'T' },
  {
    token: '{Movie Collection}',
    example: 'The Movie Collection',
    footNotes: '1',
  },
  {
    token: '{Movie CollectionThe}',
    example: "Movie's Collection, The",
    footNotes: '1',
  },
  {
    token: '{Movie CleanCollectionThe}',
    example: 'Movies Collection, The',
    footNotes: '1',
  },
  { token: '{Movie Certification}', example: 'R' },
  {
    token: '{Movie OriginalTitle}',
    example: 'Les Évadés',
    footNotes: '1',
  },
  {
    token: '{Movie CleanOriginalTitle}',
    example: 'lesevades',
    footNotes: '1',
  },
  { token: '{Release Year}', example: '1994' },
  { token: '{ImdbId}', example: 'tt0111161' },
  { token: '{TmdbId}', example: '278' },
];

const qualityTokens = [
  { token: '{Quality Full}', example: 'Bluray-1080p Proper REAL' },
  { token: '{Quality Title}', example: 'Bluray-1080p' },
  { token: '{Quality Proper}', example: 'Proper' },
  { token: '{Quality Real}', example: 'REAL' },
];

const editionTokens = [
  { token: '{Edition Tags}', example: 'Open Matte', footNotes: '1' },
  { token: '{Edition}', example: 'Open Matte' },
];

const releaseGroupTokens = [
  { token: '{Release Group}', example: 'FraMeSToR', footNotes: '1' },
];

const mediaInfoTokens = [
  { token: '{MediaInfo Simple}', example: 'x265 EAC3' },
  {
    token: '{MediaInfo Full}',
    example: 'x265 EAC3[EN+DE] [EN+DE]',
  },
  { token: '{MediaInfo Video}', example: 'x265' },
  { token: '{MediaInfo VideoCodec}', example: 'x265' },
  { token: '{MediaInfo VideoBitDepth}', example: '10' },
  { token: '{MediaInfo VideoDynamicRange}', example: 'HDR' },
  { token: '{MediaInfo VideoDynamicRangeType}', example: 'HDR10' },
  { token: '{MediaInfo 3D}', example: '3D' },
  { token: '{MediaInfo Audio}', example: 'EAC3' },
  { token: '{MediaInfo AudioCodec}', example: 'EAC3' },
  { token: '{MediaInfo AudioChannels}', example: '5.1' },
  { token: '{MediaInfo AudioLanguages}', example: '[EN+DE]' },
  { token: '{MediaInfo AudioLanguagesAll}', example: '[EN+DE]' },
  { token: '{MediaInfo SubtitleLanguages}', example: '[EN+DE]' },
  { token: '{MediaInfo SubtitleLanguagesAll}', example: '[EN+DE]' },
];

const customFormatTokens = [
  { token: '{Custom Formats}', example: 'IMAX DoVi' },
  { token: '{Custom Format:IMAX}', example: 'IMAX' },
];

const originalTokens = [
  {
    token: '{Original Filename}',
    example:
      'The.Shawshank.Redemption.1994.Open.Matte.PROPER.REAL.1080p.BluRay.x265-MVTEST',
  },
  {
    token: '{Original Title}',
    example:
      'The.Shawshank.Redemption.1994.Open.Matte.PROPER.REAL.1080p.BluRay.x265-MVTEST',
  },
];

function MovieNamingModal({
  isOpen,
  name,
  value,
  file,
  onInputChange,
  onModalClose,
}: Props) {
  const [tokenSeparator, setTokenSeparator] = useState<TokenSeparator>(' ');
  const [tokenCase, setTokenCase] = useState<TokenCase>('title');
  const [selectionStart, setSelectionStart] = useState<number | null>(null);
  const [selectionEnd, setSelectionEnd] = useState<number | null>(null);

  const handleTokenSeparatorChange = useCallback(
    ({ value }: { value: TokenSeparator }) => {
      setTokenSeparator(value);
    },
    []
  );

  const handleTokenCaseChange = useCallback(
    ({ value }: { value: TokenCase }) => {
      setTokenCase(value);
    },
    []
  );

  const handleInputSelectionChange = useCallback(
    (start: number | null, end: number | null) => {
      setSelectionStart(start);
      setSelectionEnd(end);
    },
    []
  );

  const handleOptionPress = useCallback(
    ({
      isFullFilename,
      tokenValue,
    }: {
      isFullFilename: boolean;
      tokenValue: string;
    }) => {
      if (isFullFilename) {
        onInputChange({ name, value: tokenValue });
        return;
      }

      if (selectionStart == null || selectionEnd == null) {
        onInputChange({ name, value: `${value}${tokenValue}` });
        return;
      }

      const start = value.substring(0, selectionStart);
      const end = value.substring(selectionEnd);
      const nextValue = `${start}${tokenValue}${end}`;

      onInputChange({ name, value: nextValue });
      setSelectionStart(nextValue.length - 1);
      setSelectionEnd(nextValue.length - 1);
    },
    [name, onInputChange, selectionEnd, selectionStart, value]
  );

  const renderTokens = useCallback(
    (
      tokens: Array<{ token: string; example: string; footNotes?: string }>,
      fullFilename = false,
      size?: 'small' | 'large'
    ) => {
      return tokens.map(({ token, example, footNotes }) => (
        <NamingOption
          key={token}
          token={token}
          example={example}
          footNotes={footNotes}
          isFullFilename={fullFilename}
          tokenSeparator={tokenSeparator}
          tokenCase={tokenCase}
          size={size}
          onPress={handleOptionPress}
        />
      ));
    },
    [handleOptionPress, tokenCase, tokenSeparator]
  );

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {file ? translate('FileNameTokens') : translate('FolderNameTokens')}
        </ModalHeader>

        <ModalBody>
          <div className={styles.namingSelectContainer}>
            <SelectInput<TokenSeparator>
              className={styles.namingSelect}
              name="separator"
              value={tokenSeparator}
              values={separatorOptions}
              onChange={handleTokenSeparatorChange}
            />

            <SelectInput<TokenCase>
              className={styles.namingSelect}
              name="case"
              value={tokenCase}
              values={caseOptions}
              onChange={handleTokenCaseChange}
            />
          </div>

          {file ? (
            <FieldSet legend={translate('FileNames')}>
              <div className={styles.groups}>
                {renderTokens(fileNamePresets, true, sizes.LARGE)}
              </div>
            </FieldSet>
          ) : null}

          <FieldSet legend={translate('Movie')}>
            <div className={styles.groups}>{renderTokens(movieTokens)}</div>

            <div className={styles.footNote}>
              <sup className={styles.identifier}>1</sup>
              <InlineMarkdown data={translate('MovieFootNote')} />
            </div>
          </FieldSet>

          {file ? (
            <>
              <FieldSet legend={translate('Quality')}>
                <div className={styles.groups}>
                  {renderTokens(qualityTokens)}
                </div>
              </FieldSet>

              <FieldSet legend={translate('Edition')}>
                <div className={styles.groups}>
                  {renderTokens(editionTokens)}
                </div>

                <div className={styles.footNote}>
                  <sup className={styles.identifier}>1</sup>
                  <InlineMarkdown data={translate('EditionFootNote')} />
                </div>
              </FieldSet>

              <FieldSet legend={translate('ReleaseGroup')}>
                <div className={styles.groups}>
                  {renderTokens(releaseGroupTokens)}
                </div>

                <div className={styles.footNote}>
                  <sup className={styles.identifier}>1</sup>
                  <InlineMarkdown data={translate('ReleaseGroupFootNote')} />
                </div>
              </FieldSet>

              <FieldSet legend={translate('MediaInfo')}>
                <div className={styles.groups}>
                  {renderTokens(mediaInfoTokens)}
                </div>
              </FieldSet>

              <FieldSet legend={translate('CustomFormats')}>
                <div className={styles.groups}>
                  {renderTokens(customFormatTokens)}
                </div>
              </FieldSet>

              <FieldSet legend={translate('Original')}>
                <div className={styles.groups}>
                  {renderTokens(originalTokens, false, sizes.LARGE)}
                </div>
              </FieldSet>
            </>
          ) : null}
        </ModalBody>

        <ModalFooter>
          <TextInput
            name={name}
            value={value}
            onChange={onInputChange}
            onSelectionChange={handleInputSelectionChange}
          />

          <Button onPress={onModalClose}>{translate('Close')}</Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieNamingModal;
