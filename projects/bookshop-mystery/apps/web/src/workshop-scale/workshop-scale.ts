import caseFile from './case.json';

export const WORKSHOP_SCALE_ID = 'workshop-scale';
export const workshopScale = caseFile;
export const workshopScaleCover = '/assets/workshop-scale-cover.webp';
export type TScaleClue = 'scale-photos' | 'scale-notes' | 'scale-trial';
export type TScaleRecord = keyof typeof workshopScale.records;
export type TScalePhase = keyof typeof workshopScale.observed;
type TScaleTilt = 'level' | 'box' | 'reference';

export const scaleRecords = Object.keys(workshopScale.records) as TScaleRecord[];
export const scalePhases = Object.keys(workshopScale.observed) as TScalePhase[];

export const scalePhaseLabels = {
  first: '처음 위치',
  moved: '한 칸 뒤',
} satisfies Record<TScalePhase, string>;

export const scaleTiltLabels = {
  level: '수평',
  box: '상자 쪽이 내려감',
  reference: '기준추 쪽이 내려감',
} satisfies Record<TScaleTilt, string>;

export function isScaleRecord(value: FormDataEntryValue | null): value is TScaleRecord {
  return typeof value === 'string' && Object.hasOwn(workshopScale.records, value);
}

function beamTilt(boxMoment: number, referenceMoment: number): TScaleTilt {
  if (boxMoment === referenceMoment) return 'level';
  return boxMoment > referenceMoment ? 'box' : 'reference';
}

export function scaleTrial(record: TScaleRecord, phase: TScalePhase) {
  const box = workshopScale.records[record];
  const reference = workshopScale.reference;
  const shift = phase === 'first' ? 0 : workshopScale.shift;
  const boxSlot = box.slot - shift;
  const referenceSlot = reference.slot - shift;
  return {
    box,
    reference,
    boxSlot,
    referenceSlot,
    tilt: beamTilt(box.grams * boxSlot, reference.grams * referenceSlot),
  };
}

export function firstMismatchedPhoto(record: TScaleRecord) {
  return scalePhases.find((phase) => scaleTrial(record, phase).tilt !== workshopScale.observed[phase]);
}
