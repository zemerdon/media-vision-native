import getTitleSortValue from 'Utilities/String/getTitleSortValue';

const STARTS_WITH_NUMBER_REGEX = /^\d/;

export default function getIndexOfFirstCharacter<
  T extends { sortTitle: string }
>(items: T[], character: string) {
  return items.findIndex((item) => {
    const firstCharacter = getTitleSortValue(item.sortTitle)
      .charAt(0)
      .toUpperCase();

    if (character === '#') {
      return STARTS_WITH_NUMBER_REGEX.test(firstCharacter);
    }

    return firstCharacter === character;
  });
}
