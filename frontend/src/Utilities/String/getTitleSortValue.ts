/**
 * Keep the original visible title unchanged. Punctuation at the beginning of
 * a sort title is not a sortable letter (e.g. *batteries belongs under B).
 * Unicode-aware so non-English letters remain part of the sort key.
 */
export default function getTitleSortValue(sortTitle: string | undefined) {
  return (sortTitle ?? '')
    .trim()
    .replace(/^[^\p{L}\p{N}]+/u, '')
    .toLocaleLowerCase();
}
