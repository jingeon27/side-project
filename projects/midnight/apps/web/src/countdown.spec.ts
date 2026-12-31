import dayjs from 'dayjs';
import { describe, expect, it } from 'vitest';

import { getCountdown, getPreviewCountdown } from './countdown';

describe('getCountdown', () => {
  const midnight = dayjs('2026-12-31T15:00:00Z').valueOf();

  it('shows the final second until midnight in Seoul', () => {
    expect(getCountdown(midnight - 1)).toEqual({
      year: 2027,
      days: 0,
      hours: 0,
      minutes: 0,
      seconds: 1,
      remainingSeconds: 1,
      celebrating: false,
      clock: '23:59:59',
    });
  });

  it('celebrates the new year for its first minute, even on a fresh visit', () => {
    expect(getCountdown(midnight)).toMatchObject({
      year: 2027,
      clock: '00:00:00',
      remainingSeconds: 0,
      celebrating: true,
    });
    expect(getCountdown(midnight + 59_999)).toMatchObject({
      year: 2027,
      remainingSeconds: 0,
      celebrating: true,
    });
    expect(getCountdown(midnight + 60_000)).toMatchObject({
      year: 2028,
      days: 364,
      hours: 23,
      minutes: 59,
      seconds: 0,
      celebrating: false,
    });
  });

  it('includes February 29 and carries rounded seconds into the next minute', () => {
    expect(getCountdown(dayjs('2028-02-28T23:59:00.001+09:00').valueOf())).toMatchObject({
      year: 2029,
      days: 307,
      hours: 0,
      minutes: 1,
      seconds: 0,
    });
  });
});

describe('getPreviewCountdown', () => {
  it('previews the last ten seconds without changing the Seoul clock or live countdown', () => {
    const start = dayjs('2026-12-31T12:00:00+09:00').valueOf();
    expect(getPreviewCountdown(start, start).remainingSeconds).toBe(10);
    expect(getPreviewCountdown(start + 9999, start)).toMatchObject({
      clock: '12:00:09',
      seconds: 1,
      celebrating: false,
    });
    expect(getPreviewCountdown(start + 10_000, start)).toMatchObject({
      year: 2027,
      clock: '12:00:10',
      remainingSeconds: 0,
      celebrating: true,
    });
    expect(getCountdown(start + 10_000).remainingSeconds).toBe(43_190);
  });

  it('keeps the same year when the real celebration ends during a preview', () => {
    const start = dayjs('2027-01-01T00:00:58+09:00').valueOf();
    expect(getPreviewCountdown(start + 12_000, start)).toMatchObject({
      year: 2027,
      remainingSeconds: 0,
      celebrating: true,
    });
  });
});
