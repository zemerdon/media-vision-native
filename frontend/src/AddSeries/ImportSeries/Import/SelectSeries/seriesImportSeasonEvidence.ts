/**
 * Positive, documented season evidence for manual Series identity selection.
 *
 * Directories are only the user's observed subset, not a completeness claim.
 * Provider episode metadata may be incomplete. Never turn a missing season
 * into proof that a competing production cannot have that season.
 * No automatic identity selection is performed by this helper.
 */
export interface ImportSeasonEvidence {
  observedCount: number;
  documentedObservedCount: number;
  documentedSeasonCount: number;
  label: string;
  kind: 'all' | 'some' | 'unavailable' | 'exceeded';
}

type SeasonNumberEvidence = { seasonNumber: number };

export function describeImportSeasonEvidence(
  observedSeasonNumbers: readonly number[],
  candidateSeasons: readonly SeasonNumberEvidence[] | undefined,
  corroboratedCurrentSeasonCount?: number
): ImportSeasonEvidence | undefined {
  const observed = [
    ...new Set(
      observedSeasonNumbers.filter(
        (number) => Number.isInteger(number) && number > 0 && number <= 99
      )
    ),
  ];

  // S1 alone is not distinctive evidence about a competing identity.
  if (!observed.length || (observed.length === 1 && observed[0] === 1)) {
    return undefined;
  }

  // This is valid for both ENDED and CONTINUING productions, but only
  // if the Series lookup corroborated the current count independently.
  // An ordinary episode-array length is not a verified count.
  if (
    Number.isInteger(corroboratedCurrentSeasonCount) &&
    corroboratedCurrentSeasonCount! > 0 &&
    corroboratedCurrentSeasonCount! <= 99 &&
    observed.some((number) => number > corroboratedCurrentSeasonCount!)
  ) {
    return {
      observedCount: observed.length,
      documentedObservedCount: 0,
      documentedSeasonCount: corroboratedCurrentSeasonCount!,
      label: `Seasons: current count ${corroboratedCurrentSeasonCount}, folder contains season ${Math.max(
        ...observed
      )} (excluded from auto-match)`,
      kind: 'exceeded',
    };
  }

  const documented = new Set(
    (candidateSeasons ?? [])
      .map(({ seasonNumber }) => seasonNumber)
      .filter(
        (number) => Number.isInteger(number) && number > 0 && number <= 99
      )
  );
  const supported = observed.filter((number) => documented.has(number)).length;
  const count = observed.length;

  if (!documented.size) {
    return {
      observedCount: count,
      documentedObservedCount: 0,
      documentedSeasonCount: 0,
      label: `Seasons: evidence unavailable (${count} observed)`,
      kind: 'unavailable',
    };
  }

  if (supported === count) {
    return {
      observedCount: count,
      documentedObservedCount: supported,
      documentedSeasonCount: documented.size,
      label: `Seasons: ${supported}/${count} observed documented`,
      kind: 'all',
    };
  }

  return {
    observedCount: count,
    documentedObservedCount: supported,
    documentedSeasonCount: documented.size,
    label: `Seasons: ${supported}/${count} observed documented (not an exclusion)`,
    kind: 'some',
  };
}
