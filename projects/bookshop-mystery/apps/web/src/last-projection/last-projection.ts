import caseFile from './case.json';

export const LAST_PROJECTION_ID = 'last-projection';
export const lastProjection = caseFile;
export const lastProjectionCover = '/assets/last-projection-cover.webp';
export type TProjectionClue = 'projection-log' | 'film-holder' | 'film-comparison';
export type TFilmId = keyof typeof lastProjection.films;

export const filmIds = Object.keys(lastProjection.films) as TFilmId[];

export function isFilmId(value: FormDataEntryValue | null): value is TFilmId {
  return typeof value === 'string' && Object.hasOwn(lastProjection.films, value);
}

export function overlayFilms(first: TFilmId, second: TFilmId) {
  return lastProjection.films[first].filter((cell) => lastProjection.films[second].includes(cell));
}

export function matchesProjection(cells: readonly string[]) {
  return (
    cells.length === lastProjection.screen.length &&
    lastProjection.screen.every((cell) => cells.includes(cell))
  );
}

export const matchingFilms = filmIds.flatMap((first, index) =>
  filmIds
    .slice(index + 1)
    .flatMap((second) => (matchesProjection(overlayFilms(first, second)) ? [first, second] : [])),
);
