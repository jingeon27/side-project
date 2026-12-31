import type { TMode } from './ranking';

export function readBest(mode: TMode) {
  try {
    const best = Number(localStorage.getItem('fruit-tide:best:' + mode));
    if (Number.isSafeInteger(best) && best > 0) return best;
  } catch {
    // Local records are optional when browser storage is restricted.
  }
  return 0;
}

export function keepBest(mode: TMode, score: number) {
  if (score <= readBest(mode)) return;
  try {
    localStorage.setItem('fruit-tide:best:' + mode, String(score));
  } catch {
    // A private tab can still play and receive a ranking.
  }
}
