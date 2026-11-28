import type { TReading } from './contracts';

function plainReadingCopy(value: string) {
  return value.replace(/[^\S\r\n]*(?:\u2014|&mdash;|&#(?:0*8212|x0*2014);)[^\S\r\n]*/gi, ' ').trim();
}

export function readingDisplayCopy(reading: TReading) {
  return {
    ...reading,
    interpretation: plainReadingCopy(reading.interpretation),
    action: reading.action && plainReadingCopy(reading.action),
    example: reading.example && plainReadingCopy(reading.example),
    sources: reading.sources?.map(({ id, title }) => ({ id, title: plainReadingCopy(title) })),
  };
}
