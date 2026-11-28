import dayjs from 'dayjs';
import KoreanLunarCalendar from 'korean-lunar-calendar';
import { Solar } from 'lunar-typescript';
import { z } from 'zod';

import { seoulToday } from '@/shared/seoul-time';

import { branches, stems, type TBranch, type TStem } from './calendar-symbols';
import { BirthDateError, type TBirthInput, type TElement } from './contracts';

export interface IChartPillar {
  stem: TStem;
  branch: TBranch;
}

export interface IChart {
  year: IChartPillar | null;
  month: IChartPillar | null;
  day: IChartPillar;
  time: IChartPillar | null;
  solarDate: string;
  element: TElement;
  adult: boolean;
}

function solarDate(birth: TBirthInput, today: string) {
  const digits = birth.date.replaceAll('-', '');
  const year = Number(digits.slice(0, 4));
  const month = Number(digits.slice(4, 6));
  const day = Number(digits.slice(6));
  if (year < 1900 || year > Number(today.slice(0, 4))) {
    throw new BirthDateError('1900년부터 오늘까지의 생년월일을 입력해 주세요.');
  }
  if (birth.calendar === 'solar') {
    const date = digits.slice(0, 4) + '-' + digits.slice(4, 6) + '-' + digits.slice(6);
    if (!z.iso.date().safeParse(date).success || date > today) {
      throw new BirthDateError('양력 생년월일을 확인해 주세요.');
    }
    return { year, month, day, iso: date };
  }

  const lunar = new KoreanLunarCalendar();
  if (!lunar.setLunarDate(year, month, day, birth.leapMonth)) {
    throw new BirthDateError('음력 생년월일과 윤달 여부를 확인해 주세요.');
  }
  const solar = lunar.getSolarCalendar();
  const iso = [solar.year, solar.month, solar.day].map((part) => String(part).padStart(2, '0')).join('-');
  if (iso > today) throw new BirthDateError('오늘까지의 생년월일을 입력해 주세요.');
  return { ...solar, iso };
}

function readPillar(cycle: string): IChartPillar {
  const stem = cycle[0] as TStem;
  const branch = cycle[1] as TBranch;
  if (!Object.hasOwn(stems, stem) || !Object.hasOwn(branches, branch)) {
    throw new Error('Invalid birth chart pillar');
  }
  return { stem, branch };
}

export function calculateChart(birth: TBirthInput, today = seoulToday()): IChart {
  const date = solarDate(birth, today);
  const hour = birth.time ? Number(birth.time.slice(0, 2)) : 0;
  const minute = birth.time ? Number(birth.time.slice(3)) : 0;
  const wallClock = Solar.fromYmdHms(date.year, date.month, date.day, hour, minute, 0);
  // The solar-term table in lunar-typescript uses UTC+8. Day and hour pillars use Korean wall time.
  const terms = wallClock.nextHour(-1).getLunar().getEightChar();
  const endTerms = birth.time
    ? terms
    : Solar.fromYmdHms(date.year, date.month, date.day, 22, 59, 59).getLunar().getEightChar();
  const wallChart = wallClock.getLunar().getEightChar();
  const day = readPillar(wallChart.getDay());

  return {
    year: terms.getYear() === endTerms.getYear() ? readPillar(terms.getYear()) : null,
    month: terms.getMonth() === endTerms.getMonth() ? readPillar(terms.getMonth()) : null,
    day,
    time: birth.time ? readPillar(wallChart.getTime()) : null,
    solarDate: date.iso,
    element: stems[day.stem].element,
    adult: dayjs(today).diff(dayjs(date.iso), 'year') >= 19,
  };
}
