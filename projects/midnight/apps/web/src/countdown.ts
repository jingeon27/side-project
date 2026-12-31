import dayjs from 'dayjs';
import utc from 'dayjs/plugin/utc';

dayjs.extend(utc);

function seoulTime(timestamp: number) {
  // KST는 연중 UTC+9다. 기기 시간대의 서머타임이 달력 연산에 끼어들지 않도록 UTC에서 계산한다.
  return dayjs.utc(timestamp).add(9, 'hour');
}

function countdown(year: number, clock: string, remainingMs: number) {
  const remainingSeconds = Math.max(0, Math.ceil(remainingMs / 1000));

  return {
    year,
    days: Math.floor(remainingSeconds / 86_400),
    hours: Math.floor(remainingSeconds / 3600) % 24,
    minutes: Math.floor(remainingSeconds / 60) % 60,
    seconds: remainingSeconds % 60,
    remainingSeconds,
    celebrating: remainingSeconds === 0,
    clock,
  };
}

export function getCountdown(nowMs: number) {
  const now = seoulTime(nowMs);
  const newYear = now.startOf('year');
  const target = now.diff(newYear) < 60_000 ? newYear : newYear.add(1, 'year');

  return countdown(target.year(), now.format('HH:mm:ss'), target.diff(now));
}

export function getPreviewCountdown(nowMs: number, startedAtMs: number) {
  return countdown(
    getCountdown(startedAtMs).year,
    seoulTime(nowMs).format('HH:mm:ss'),
    10_000 - Math.max(0, nowMs - startedAtMs),
  );
}
