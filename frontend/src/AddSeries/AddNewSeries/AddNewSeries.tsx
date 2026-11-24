import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { exactTvdbSeriesSearchCandidates } from 'AddSeries/ImportSeries/Import/seriesImportMatching';
import Alert from 'Components/Alert';
import TextInput from 'Components/Form/TextInput';
import Icon from 'Components/Icon';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import useDebounce from 'Helpers/Hooks/useDebounce';
import useQueryParams from 'Helpers/Hooks/useQueryParams';
import { icons, kinds } from 'Helpers/Props';
import { getSeriesIdentityKey } from 'Series/useExistingSeries';
import { useHasSeries } from 'Series/useSeries';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import AddNewSeriesSearchResult from './AddNewSeriesSearchResult';
import { useLookupSeries } from './useAddSeries';
import styles from './AddNewSeries.css';

function AddNewSeries() {
  const { term: initialTerm = '' } = useQueryParams<{ term: string }>();
  const hasSeries = useHasSeries();
  const [term, setTerm] = useState(initialTerm);
  const searchInputRef = useRef<HTMLInputElement>(null);
  const [isFetching, setIsFetching] = useState(false);
  const query = useDebounce(term, term ? 300 : 0);

  const handleSearchInputChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setTerm(value);
      setIsFetching(!!value.trim());
    },
    []
  );

  const handleClearSeriesLookupPress = useCallback(() => {
    setTerm('');
    setIsFetching(false);
    searchInputRef.current?.focus();
  }, []);

  const { isFetching: isFetchingApi, error, data } = useLookupSeries(query);

  useEffect(() => {
    setIsFetching(isFetchingApi);
  }, [isFetchingApi]);

  useEffect(() => {
    setTerm(initialTerm);
  }, [initialTerm]);

  // Display only exact whole-title TVDb matches. Broad results are not
  // alternatives; never include them merely because a search word overlaps.
  // The lookup response is still retained for safety and ambiguity checks.
  // Direct provider-ID lookups are unaffected.
  const titleLookup =
    !!query.trim() &&
    !/^(?:tvdb(?:id)?|imdb|tmdb|anilist|mal):/i.test(query.trim());
  const tvdbOnly =
    data.length > 0 && data.every((item) => item.metadataSource === 'tvdb');
  const visibleResults = useMemo(
    () =>
      titleLookup && tvdbOnly
        ? exactTvdbSeriesSearchCandidates(query, data)
        : data,
    [query, data, titleLookup, tvdbOnly]
  );
  return (
    <PageContent title={translate('AddNewSeries')}>
      <PageContentBody>
        <div className={styles.searchContainer}>
          <div className={styles.searchIconContainer}>
            <Icon name={icons.SEARCH} size={20} />
          </div>

          <TextInput
            ref={searchInputRef}
            className={styles.searchInput}
            name="seriesLookup"
            value={term}
            placeholder="eg. Breaking Bad, tvdb:81189, imdb:tt0903747"
            autoFocus={true}
            onChange={handleSearchInputChange}
          />

          <Button
            className={styles.clearLookupButton}
            onPress={handleClearSeriesLookupPress}
          >
            <Icon name={icons.REMOVE} size={20} />
          </Button>
        </div>

        {isFetching ? <LoadingIndicator /> : null}

        {!isFetching && !!error ? (
          <div className={styles.message}>
            <div className={styles.helpText}>
              {translate('AddNewSeriesError')}
            </div>

            <Alert kind={kinds.DANGER}>{getErrorMessage(error)}</Alert>
          </div>
        ) : null}

        {!isFetching && !error && !!visibleResults.length ? (
          <div className={styles.searchResults}>
            {visibleResults.map((item) => {
              return (
                <AddNewSeriesSearchResult
                  key={
                    getSeriesIdentityKey(item) ?? `${item.title}-${item.year}`
                  }
                  series={item}
                />
              );
            })}
          </div>
        ) : null}

        {!isFetching && !error && !visibleResults.length && term ? (
          <div className={styles.message}>
            <div className={styles.noResults}>
              {titleLookup && tvdbOnly
                ? 'No exact-title TVDb match found'
                : translate('CouldNotFindResults', { term })}
            </div>
            <div>Search with TVDB (tvdb:81189) or IMDb (imdb:tt0903747).</div>
            <div>{translate('WhyCantIFindMyShow')}</div>
          </div>
        ) : null}

        {term ? null : (
          <div className={styles.message}>
            <div className={styles.helpText}>
              {translate('AddNewSeriesHelpText')}
            </div>
            <div>Search with TVDB (tvdb:81189) or IMDb (imdb:tt0903747).</div>
          </div>
        )}

        {!term && !hasSeries ? (
          <div className={styles.message}>
            <div className={styles.noSeriesText}>
              {translate('NoSeriesHaveBeenAdded')}
            </div>
            <div>
              <Button to="/add/import" kind={kinds.PRIMARY}>
                {translate('ImportExistingSeries')}
              </Button>
            </div>
          </div>
        ) : null}

        <div />
      </PageContentBody>
    </PageContent>
  );
}

export default AddNewSeries;
