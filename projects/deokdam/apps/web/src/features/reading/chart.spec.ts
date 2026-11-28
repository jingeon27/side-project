import { describe, expect, it } from 'vitest';

import { calculateChart } from './chart';

describe('Korean birth chart', () => {
  const today = '2026-11-27';
  const solar = { calendar: 'solar', leapMonth: false, time: '' } as const;

  it('uses the Korean leap lunar month and matches its corresponding solar day', () => {
    const lunar = calculateChart({ calendar: 'lunar', date: '20230201', leapMonth: true, time: '' }, today);
    expect(lunar).toEqual(calculateChart({ ...solar, date: '2023-03-22' }, today));
    expect(lunar).toMatchObject({
      solarDate: '2023-03-22',
      year: { stem: '癸', branch: '卯' },
      month: { stem: '乙', branch: '卯' },
      day: { stem: '己', branch: '卯' },
      time: null,
      element: 'earth',
    });
    expect(() =>
      calculateChart({ calendar: 'lunar', date: '20230401', leapMonth: true, time: '' }, today),
    ).toThrow();
  });

  it('changes year and month at the Korean 입춘 instant and leaves them unknown without a time', () => {
    // KASI's 2024 calendar places 입춘 at 17:27 KST.
    expect(calculateChart({ ...solar, date: '2024-02-04', time: '17:20' }, today)).toMatchObject({
      year: { stem: '癸', branch: '卯' },
      month: { stem: '乙', branch: '丑' },
      time: { stem: '辛', branch: '酉' },
    });
    expect(calculateChart({ ...solar, date: '2024-02-04', time: '17:35' }, today)).toMatchObject({
      year: { stem: '甲', branch: '辰' },
      month: { stem: '丙', branch: '寅' },
    });
    expect(calculateChart({ ...solar, date: '2024-02-04' }, today)).toMatchObject({
      year: null,
      month: null,
      time: null,
    });
  });

  it('rejects impossible or future dates and computes adult eligibility from the solar birthday', () => {
    expect(() => calculateChart({ ...solar, date: '2021-02-29' }, today)).toThrow();
    expect(() => calculateChart({ ...solar, date: '2026-11-28' }, today)).toThrow();
    expect(calculateChart({ ...solar, date: '2007-11-27' }, today).adult).toBe(true);
    expect(calculateChart({ ...solar, date: '2007-11-28' }, today).adult).toBe(false);
  });
});
