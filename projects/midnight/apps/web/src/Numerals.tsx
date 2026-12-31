import { memo } from 'react';

// Drawn on a 70 × 100 grid with an optical overshoot for curves. The same
// outlines are used for the date and the last ten seconds, even after rollover.
const figures = [
  'M35-1C56-1 68 21 68 50S56 101 35 101 2 79 2 50 14-1 35-1ZM35 2C22 2 18 19 18 50S22 98 35 98 52 81 52 50 48 2 35 2Z',
  'M8 100V97C26 96 30 96 30 87V17C30 12 29 11 12 15V12C25 9 37 4 43-1H45V87C45 96 49 96 65 97V100Z',
  'M4 26C9 7 22-1 38-1C54-1 65 8 65 23C65 43 44 55 27 71L12 86H47C60 86 63 83 66 72H69L63 100H2V97L23 72C38 55 49 41 49 25C49 12 42 5 31 5C19 5 11 15 7 27Z',
  'M5 21Q16-1 38-1C54-1 62 8 62 20Q62 36 41 45C55 45 67 53 67 68C67 88 50 101 28 101C11 101 3 95 3 88Q3 81 10 81C20 81 15 98 31 98C44 98 51 87 51 72C51 52 40 46 20 52L19 49C35 44 48 36 48 21C48 10 41 5 32 5Q16 5 8 23Z',
  'M55 0V65H69V74H55V89Q55 97 67 97V100H27V97Q40 97 40 89V74H1V69L51 0ZM40 21 8 65H40Z',
  'M16 0H64L60 13H18L14 39C40 30 66 39 66 65C66 86 50 101 28 101C10 101 3 94 3 87Q3 80 10 80C20 80 16 98 31 98C44 98 51 86 51 70Q51 34 9 45Z',
  'M62 2C35 7 21 26 19 52C37 30 68 41 68 68C68 87 55 101 35 101C14 101 2 86 2 61C2 22 32 1 62-1ZM36 46Q25 46 18 58C17 85 23 98 36 98C47 98 52 87 52 70C52 54 47 46 36 46Z',
  'M4 0H68V3C46 46 40 66 37 100H20C25 74 44 41 59 14H21C10 14 7 16 4 28H1Z',
  'M23 50Q5 39 5 24C5 10 17-1 36-1C53-1 64 9 64 22Q64 37 46 45C58 52 67 60 67 75C67 91 53 101 33 101C14 101 2 91 2 76Q2 60 23 50ZM43 43Q53 36 53 22C53 10 46 2 35 2C24 2 18 9 18 18Q18 31 43 43ZM26 52Q15 60 15 76C15 89 22 98 35 98C46 98 54 91 54 80Q54 65 26 52Z',
  'M8 98C35 93 49 74 51 48C33 70 2 59 2 32C2 13 15-1 35-1C56-1 68 14 68 39C68 78 38 99 8 101ZM34 54Q45 54 52 42C53 15 47 2 34 2C23 2 18 13 18 30C18 46 23 54 34 54Z',
];

export const Numerals = memo(function Numerals({ value }: { value: number }) {
  const digits = String(value);
  const width = digits.length * 74 - 4;
  return (
    <svg className="numerals" aria-hidden="true" viewBox={`0 0 ${width} 100`}>
      <defs>
        <linearGradient id="bullion" x1=".03" y1="0" x2=".12" y2="1">
          <stop stopColor="#ffeda8" />
          <stop offset=".07" stopColor="#fffde4" />
          <stop offset=".19" stopColor="#ffeab2" />
          <stop offset=".36" stopColor="#ffcf77" />
          <stop offset=".51" stopColor="#d48b39" />
          <stop offset=".54" stopColor="#ffcb71" />
          <stop offset=".68" stopColor="#ffe9a9" />
          <stop offset=".83" stopColor="#fffad5" />
          <stop offset=".965" stopColor="#e6a249" />
          <stop offset="1" stopColor="#ffdd84" />
        </linearGradient>
        <linearGradient id="wall" x1="0" y1="0" x2=".95" y2=".4">
          <stop stopColor="#fbb648" />
          <stop offset=".2" stopColor="#723a15" />
          <stop offset=".33" stopColor="#f8bb5b" />
          <stop offset=".48" stopColor="#8c3e0b" />
          <stop offset=".6" stopColor="#67351b" />
          <stop offset=".73" stopColor="#f5b448" />
          <stop offset=".87" stopColor="#662805" />
          <stop offset="1" stopColor="#bc7c30" />
        </linearGradient>
        <linearGradient id="shine" gradientUnits="userSpaceOnUse" x1="-50" x2="0" y1="0" y2="12">
          <stop stopColor="#fff" stopOpacity="0" />
          <stop offset=".52" stopColor="#fffefa" stopOpacity=".9" />
          <stop offset="1" stopColor="#fff" stopOpacity="0" />
          <animateTransform
            attributeName="gradientTransform"
            type="translate"
            values={`-20 0;${width + 85} 0;${width + 85} 0`}
            keyTimes="0;.35;1"
            dur="6s"
            repeatCount="indefinite"
          />
        </linearGradient>
        <g id="cast" fillRule="evenodd">
          {Array.from(digits, (digit, index) => (
            <path key={index} transform={`translate(${index * 74} 0)`} d={figures[Number(digit)]} />
          ))}
        </g>
      </defs>
      <g strokeLinejoin="round">
        <use className="base" href="#cast" fill="url(#wall)" stroke="#ffb851" strokeWidth=".55" y="3" />
        <use href="#cast" fill="url(#wall)" stroke="url(#wall)" strokeWidth="1" y="1.35" />
        <use href="#cast" fill="url(#bullion)" stroke="#fffbd4" strokeWidth="1" />
        <use href="#cast" fill="none" stroke="url(#wall)" strokeWidth=".59" y=".48" />
        <use className="sheen" href="#cast" fill="url(#shine)" />
      </g>
    </svg>
  );
});
