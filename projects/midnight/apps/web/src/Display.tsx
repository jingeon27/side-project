import { Annulus } from './Annulus';
import type { getCountdown } from './countdown';
import { Numerals } from './Numerals';

type TTime = ReturnType<typeof getCountdown>;

function Clock({ time }: { time: TTime }) {
  const units = [
    { value: time.days, label: '일' },
    { value: time.hours, label: '시간' },
    { value: time.minutes, label: '분' },
    { value: time.seconds, label: '초' },
  ];

  return (
    <div
      className={time.days > 0 ? 'clock with-days' : 'clock'}
      role="timer"
      aria-label={units.map(({ value, label }) => value + label).join(' ')}
    >
      {units.slice(time.days === 0 ? 1 : 0).map(({ value, label }) => (
        <div className="unit" key={label} aria-hidden="true">
          <span className="digits">
            {Array.from(String(value).padStart(2, '0'), (digit, i) => (
              <span key={i} className="place">
                <span key={digit}>{digit}</span>
              </span>
            ))}
          </span>
          <span className="label">{label}</span>
        </div>
      ))}
    </div>
  );
}

function Year({ year }: { year: number }) {
  return (
    <div className="year">
      <Numerals value={year} />
      <i className="glint" />
      <i className="glint" />
    </div>
  );
}

function Face({ time, preview }: { time: TTime; preview: boolean }) {
  if (time.celebrating) {
    return (
      <div className="welcome">
        <span className="eyebrow" aria-hidden="true">
          Happy New Year
        </span>
        <Year year={time.year} />
        <div className="filigree" aria-hidden="true">
          <i />
        </div>
        <h1>새해 복 많이 받으세요!</h1>
      </div>
    );
  }
  if (time.remainingSeconds <= 10) {
    return (
      <div className="finale">
        <h1 className="eyebrow">{time.year}년 새해까지</h1>
        <div className="last-second" key={time.remainingSeconds}>
          <Numerals value={time.remainingSeconds} />
        </div>
        {preview && <span className="preview-tag">미리보기</span>}
      </div>
    );
  }
  return (
    <>
      <h1 className="eyebrow" aria-label={`${time.year}년 새해까지`}>
        New Year Countdown
      </h1>
      <Year year={time.year} />
      <div className="filigree" aria-hidden="true">
        <i />
      </div>
      <Clock time={time} />
    </>
  );
}

export function Display({ time, preview }: { time: TTime; preview: boolean }) {
  const finale = time.remainingSeconds <= 10;
  // Use a matrix so CSS follows the shortest arc when a tab wakes or the preview ends.
  const angle = (-time.seconds * Math.PI) / 30;
  const sin = Math.sin(angle);
  const cos = Math.cos(angle);
  return (
    <div className="display">
      <Annulus />
      <div
        className="sweep"
        aria-hidden="true"
        style={{ transform: `matrix(${cos},${sin},${-sin},${cos},0,0)` }}
      >
        <i className="glint" />
      </div>
      <span className="sr-only" role="status">
        {finale &&
          (time.celebrating ? `${time.year}년 새해 복 많이 받으세요!` : `${time.remainingSeconds}초`)}
      </span>
      <Face time={time} preview={preview} />
    </div>
  );
}
