import React, { useCallback, useState } from 'react';
import NumberInput, { NumberInputChanged } from 'Components/Form/NumberInput';
import Button from 'Components/Link/Button';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { sizes } from 'Helpers/Props';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import QualityDefinitionModel from 'Quality/QualityDefinitionModel';
import formatBytes from 'Utilities/Number/formatBytes';
import {
  runtimeMinutes,
  sizeInMiB,
  targetMiBPerMinute,
} from './qualitySizeMath';
import styles from './QualitySizeCalculatorModal.css';

interface Props {
  isOpen: boolean;
  manager: 'series' | 'movie';
  onModalClose: () => void;
}

function displayLimit(
  sizeRate: number | null,
  duration: number,
  isMinimum: boolean
) {
  if (sizeRate == null || (!isMinimum && sizeRate === 0)) {
    return isMinimum ? 'No minimum' : 'Unlimited';
  }

  const totalMiB = sizeInMiB(sizeRate, duration);

  if (totalMiB == null) {
    return isMinimum ? 'No minimum' : 'Unlimited';
  }

  return `${Math.round(totalMiB).toLocaleString()} MiB / ${(
    totalMiB / 1024
  ).toFixed(2)} GiB`;
}

function QualitySizeCalculatorModal({ isOpen, manager, onModalClose }: Props) {
  const [hours, setHours] = useState(1);
  const [minutes, setMinutes] = useState(30);
  const [targetGiB, setTargetGiB] = useState(8);
  const path =
    manager === 'movie' ? '/movie/qualitydefinition' : '/qualitydefinition';
  const query = useApiQuery<QualityDefinitionModel[]>({
    path,
    apiRoot: manager === 'movie' ? MOVIE_API_ROOT : undefined,
    queryOptions: { enabled: isOpen },
  });

  const handleHoursChange = useCallback(({ value }: NumberInputChanged) => {
    setHours(value ?? 0);
  }, []);

  const handleMinutesChange = useCallback(({ value }: NumberInputChanged) => {
    setMinutes(value ?? 0);
  }, []);

  const handleTargetChange = useCallback(({ value }: NumberInputChanged) => {
    setTargetGiB(value ?? 0);
  }, []);

  const duration = runtimeMinutes(hours, minutes);
  const requestedRate = targetMiBPerMinute(targetGiB, duration);

  return (
    <Modal isOpen={isOpen} size={sizes.EXTRA_LARGE} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          Quality Size Calculator — {manager === 'movie' ? 'Movies' : 'Series'}
        </ModalHeader>
        <ModalBody>
          <p className={styles.explanation}>
            Compare saved quality definitions against a runtime, or calculate
            the MiB/min setting needed for your target file size. This is
            read-only and never saves or resets your definitions. Unsaved
            quality edits are not included.
          </p>

          <div className={styles.controls}>
            <label className={styles.input}>
              Runtime — hours
              <NumberInput
                name="calculatorHours"
                min={0}
                max={99}
                value={hours}
                onChange={handleHoursChange}
              />
            </label>
            <label className={styles.input}>
              Minutes
              <NumberInput
                name="calculatorMinutes"
                min={0}
                max={59}
                value={minutes}
                onChange={handleMinutesChange}
              />
            </label>
            <label className={styles.input}>
              Desired file size — GiB
              <NumberInput
                name="calculatorTargetGiB"
                min={0}
                max={10000}
                isFloat={true}
                value={targetGiB}
                onChange={handleTargetChange}
              />
            </label>
          </div>

          <div className={styles.result}>
            {duration <= 0 ? 'Enter a runtime greater than zero.' : null}
            {duration > 0 && requestedRate == null
              ? 'Enter a desired file size to calculate MiB/min.'
              : null}
            {duration > 0 && requestedRate != null ? (
              <>
                Target: <strong>{requestedRate.toFixed(2)} MiB/min</strong> (
                {formatBytes(requestedRate * 1024 * 1024 * 60)}/hour)
              </>
            ) : null}
          </div>

          {query.isFetching ? <p>Loading saved quality definitions…</p> : null}
          {query.isError ? (
            <p>Unable to load saved quality definitions.</p>
          ) : null}

          {!query.isError && duration > 0 ? (
            <div className={styles.tableContainer}>
              <table className={styles.table}>
                <thead>
                  <tr>
                    <th>Quality</th>
                    <th>Min</th>
                    <th>Preferred</th>
                    <th>Max</th>
                  </tr>
                </thead>
                <tbody>
                  {(query.data ?? []).map((definition) => (
                    <tr key={definition.id}>
                      <td>{definition.title || definition.quality.name}</td>
                      <td>
                        {displayLimit(definition.minSize, duration, true)}
                      </td>
                      <td>
                        {displayLimit(
                          definition.preferredSize,
                          duration,
                          false
                        )}
                      </td>
                      <td>
                        {displayLimit(definition.maxSize, duration, false)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : null}
        </ModalBody>
        <ModalFooter>
          <Button onPress={onModalClose}>Close</Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default QualitySizeCalculatorModal;
