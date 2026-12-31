export const colors = [
  ['#ffbf72', '#ffe6b6', '#fffbec'],
  ['#ff9d48', '#ffd693', '#fff7d9'],
  ['#95b9e1', '#e2f1ff', '#fbffff'],
  ['#ebbd8a', '#fff2d1', '#fffef4'],
  ['#ffae5a', '#ffdc98', '#fffbe0'],
] as const;

export interface IBurst {
  x: number;
  y: number;
  radius: number;
  start: number;
  palette: (typeof colors)[number];
  heart?: boolean;
}

export interface ISky {
  canvas: HTMLCanvasElement;
  resize(width: number, height: number, dial: number, axis: number): void;
  paint(elapsed: number, bursts: IBurst[], celebrating: boolean, finalSeconds: number): void;
  dispose(): void;
}

export const duration = 3250;
export const climb = 810;
export const range = (count: number) => Array.from({ length: count }, (_, index) => index);

// Leave a gap above the bursts on the left and below them on the right for the planets.
const landscape = [
  [0.09, 0.523, 0.167],
  [0.837, 0.273, 0.171],
  [0.191, 0.566, 0.096],
  [0.955, 0.342, 0.09],
  [0.052, 0.485, 0.165],
  [0.892, 0.297, 0.189],
  [0.164, 0.515, 0.159],
  [0.783, 0.17, 0.091],
] as const;
const portrait = [
  [0.085, 0.699, 0.243],
  [0.824, 0.166, 0.269],
  [0.951, 0.664, 0.219],
  [0.505, 0.113, 0.164],
  [0.82, 0.192, 0.334],
  [0.152, 0.67, 0.269],
  [0.56, 0.15, 0.185],
  [0.918, 0.62, 0.168],
] as const;

export function choreography(elapsed: number, narrow: boolean, celebrating: boolean) {
  const anchors = narrow ? portrait : landscape;
  const interval = celebrating ? 385 : 774;
  const offset = 1470;
  const latest = Math.floor((elapsed + offset + climb) / interval);
  const count = Math.ceil((duration + climb) / interval);
  return range(count).flatMap((step): IBurst[] => {
    const index = latest - step;
    const start = index * interval - offset;
    const age = elapsed - start;
    if (age < -climb || age >= duration) return [];
    const palette = colors[(Math.abs(index) * 3) % colors.length] ?? colors[0];
    if (!celebrating) {
      const [x, y, radius] = anchors[(index + anchors.length) % anchors.length] ?? anchors[0];
      return [{ x, y, radius, palette, start }];
    }
    const heart = index % 7 === 1;
    const heartX = index % 2 ? 0.79 : 0.21;
    const heartRadius = narrow ? 0.224 : 0.159;
    return [
      {
        x: heart ? heartX : 0.07 + Math.abs(Math.sin(index * 2.32)) * 0.86,
        y: heart ? 0.185 : 0.14 + Math.abs(Math.cos(index * 1.6)) * 0.42,
        radius: heart ? heartRadius : 0.237,
        palette: heart ? colors[0] : palette,
        heart,
        start,
      },
    ];
  });
}
