import React, { ChangeEvent, useCallback } from 'react';
import Icon from 'Components/Icon';
import Popover from 'Components/Tooltip/Popover';
import { icons } from 'Helpers/Props';
import styles from './OptimizationPercentField.css';

interface Props {
  value: number;
  onChange: (value: number) => void;
}

/**
 * Optional, presentation-only threshold. Zero delegates the decision to the
 * current Quality Profile; other percentages add a filter without overriding
 * profile minimum, preferred or maximum sizes.
 */
function OptimizationPercentField({ value, onChange }: Props) {
  const handleChange = useCallback(
    (event: ChangeEvent<HTMLInputElement>) => {
      const parsed = event.target.valueAsNumber;

      // Keep invalid/empty values explicit so the Optimize button stays
      // disabled until the operator enters an integer from 0 through 90.
      onChange(event.target.value === '' ? NaN : parsed);
    },
    [onChange]
  );

  return (
    <div className={styles.root}>
      <div className={styles.heading}>
        <label htmlFor="optimizationMinimumSavings">Minimum Size Saving</label>

        <Popover
          contentRole="dialog"
          accessibleLabel="About minimum size saving"
          anchor={<Icon name={icons.INFO} />}
          title="Minimum Size Saving (%)"
          body={
            <div className={styles.explanation}>
              <p>
                <strong>0% (default):</strong> The existing Quality Profile
                decides using its minimum, preferred and maximum sizes. Release
                Profiles and all normal quality checks still apply.
              </p>
              <p>
                <strong>Above 0%:</strong> Adds a minimum space-saving
                requirement for smaller same-quality replacements only. It never
                changes the Quality Profile or prevents a genuine higher-quality
                upgrade.
              </p>
              <p>
                Example: a 10 GiB file with a preferred size of 8 GiB can
                improve to 9 GiB with 0%, but a 20% minimum would exclude that
                10% saving.
              </p>
              <p>Series and Movies remember their values independently.</p>
            </div>
          }
        />
      </div>
      <div className={styles.inputWrapper}>
        <input
          className={styles.input}
          aria-label="Minimum size saving percentage"
          id="optimizationMinimumSavings"
          name="optimizationMinimumSavings"
          type="number"
          inputMode="numeric"
          min={0}
          max={90}
          step={1}
          value={Number.isNaN(value) ? '' : value}
          onChange={handleChange}
        />
        <span className={styles.unit}>%</span>
      </div>
      <span className={styles.hint}>
        {value === 0
          ? 'Off — follow the assigned Quality Profile'
          : 'Additional minimum saving for same-quality replacements'}
      </span>
    </div>
  );
}

export default OptimizationPercentField;
