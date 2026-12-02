import caseFile from './case.json';

export const GREENHOUSE_SHADOW_ID = 'greenhouse-shadow';
export const greenhouseShadow = caseFile;
export const greenhouseShadowCover = '/assets/greenhouse-shadow-cover.webp';
export type TShadowClue = 'shadow-photo' | 'greenhouse-plan' | 'lamp-comparison';
export type TLampStand = keyof typeof greenhouseShadow.stands;

export const lampStands = Object.keys(greenhouseShadow.stands) as TLampStand[];

export function isLampStand(value: FormDataEntryValue | null): value is TLampStand {
  return typeof value === 'string' && Object.hasOwn(greenhouseShadow.stands, value);
}

export function readShadow(stand: TLampStand) {
  const { lampHeight, rodHeight, drainY, rods, stands } = greenhouseShadow;
  const lamp = stands[stand];
  const extension = rodHeight / (lampHeight - rodHeight);
  const aTipX = rods.a.x + (rods.a.x - lamp.x) * extension;
  const bTipY = rods.b.y + (rods.b.y - lamp.y) * extension;

  return { aSide: aTipX < rods.a.x ? 'left' : 'right', bReachesDrain: bTipY >= drainY } as const;
}

export function shadowMatchesPhoto(stand: TLampStand) {
  const shadow = readShadow(stand);
  return (
    shadow.aSide === greenhouseShadow.photo.aSide &&
    shadow.bReachesDrain === greenhouseShadow.photo.bReachesDrain
  );
}
