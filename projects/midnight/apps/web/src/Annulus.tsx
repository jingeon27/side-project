import { memo } from 'react';

import { range } from './sky/bursts';

const numerals = ['XII', 'I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI'];

// Draw the dial once. Only the light on the minute track advances with the clock.
export const Annulus = memo(function Annulus() {
  return (
    <svg className="dial" viewBox="-500 -500 1000 1000" aria-hidden="true">
      <defs>
        <linearGradient id="brass" x1="0" y1="0" x2=".85" y2="1">
          <stop stopColor="#985525" />
          <stop offset=".14" stopColor="#f9c469" />
          <stop offset=".24" stopColor="#fff8d8" />
          <stop offset=".305" stopColor="#c38b4c" />
          <stop offset=".46" stopColor="#845130" />
          <stop offset=".58" stopColor="#fff2b2" />
          <stop offset=".7" stopColor="#d19244" />
          <stop offset=".86" stopColor="#fff8cc" />
          <stop offset="1" stopColor="#bd7026" />
        </linearGradient>
        <linearGradient id="facet">
          <stop stopColor="#b07334" />
          <stop offset=".5" stopColor="#fff3bc" />
          <stop offset=".52" stopColor="#a2632f" />
          <stop offset="1" stopColor="#ffdf8b" />
        </linearGradient>
        <radialGradient id="jewel">
          <stop stopColor="#fffeee" />
          <stop offset=".07" stopColor="#ffffcc" />
          <stop offset=".22" stopColor="#ffbb48" stopOpacity=".68" />
          <stop offset=".55" stopColor="#ff9226" stopOpacity=".14" />
          <stop offset="1" stopColor="#ff9226" stopOpacity="0" />
        </radialGradient>
        <path
          id="ray"
          d="M0-38 3-5 21 0 3 4 0 38 -3 4 -21 0 -3-5Z"
          fill="url(#facet)"
          stroke="#fff1bc"
          strokeWidth=".9"
        />
        <g id="pole">
          <path d="M0-38 12 0 0 38 -12 0Z" fill="#07152e" stroke="#ffe098" strokeWidth="1.4" />
          <path d="M0-21 27 0 0 21 -27 0Z" fill="#09162d" stroke="#ddaf6e" />
          <use href="#ray" />
          <circle r="37" fill="url(#jewel)" />
          <circle r="3.5" fill="white" />
        </g>
        <g id="minute">
          <path d="M0-449V-431 M0-409V-407" stroke="#f2bf78" strokeWidth="2" />
          <path
            d="M0-448V-438"
            transform="rotate(2)"
            stroke="#ffc774"
            strokeOpacity=".65"
            strokeWidth="1.25"
          />
          <path
            d="M0-448V-438"
            transform="rotate(4)"
            stroke="#ffc774"
            strokeOpacity=".65"
            strokeWidth="1.25"
          />
        </g>
        <g id="hour">
          <path d="M0-460 5-439 0-418 -5-439Z" fill="url(#facet)" stroke="#f6cb83" />
          <path d="M0-452 V-418 M0-353 V-347" stroke="#fed293" strokeWidth="1.3" />
          <circle cy="-414" r="2.5" fill="#ffeac4" />
          <circle cy="-453" r="14" fill="url(#jewel)" />
        </g>
      </defs>
      <g stroke="url(#brass)" fill="none">
        <circle r="483" strokeWidth="1" opacity=".51" />
        <circle r="470" strokeWidth="2.5" strokeDasharray="1.3 7.7" opacity=".76" />
        <circle r="457" strokeWidth="1.2" />
        <circle r="450" strokeWidth="3" />
        <circle r="428" strokeWidth=".9" opacity=".71" />
        <circle r="409" strokeWidth="1.6" opacity=".8" />
        <circle r="357" strokeWidth="1" opacity=".48" />
        <circle r="347" strokeDasharray="1 7" strokeWidth="1.5" opacity=".67" />
      </g>
      {range(60).map((i) => (
        <use key={i} href="#minute" transform={`rotate(${i * 6})`} />
      ))}
      {numerals.map((roman, i) => (
        <g key={roman} transform={`rotate(${i * 30})`}>
          <use href="#hour" />
          {i % 3 === 0 && <use href="#pole" y="-473" />}
          <text
            textAnchor="middle"
            y="1"
            dy=".31em"
            transform={`translate(0 -383) rotate(${-i * 30})`}
            fill="#f8dba4"
            fontSize={i % 3 === 0 ? 35 : 28}
          >
            {roman}
          </text>
        </g>
      ))}
    </svg>
  );
});
