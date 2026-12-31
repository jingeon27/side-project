import { climb, colors, duration, range, type IBurst, type ISky } from './bursts';

const tail = range(16);
const rings = [46, 31, 16].flatMap((size, ring) =>
  range(size).map((index) => {
    const angle = (Math.PI * 2 * (index + ring / 3)) / size;
    const speed = (1 - ring * 0.24) * (0.84 + Math.random() * 0.23);
    return {
      dx: speed * Math.cos(angle),
      dy: speed * Math.sin(angle),
      ring,
      life: 0.68 + 0.32 * Math.random(),
      seed: Math.random() * 17,
    };
  }),
);

// The outline of the heart follows a parametric curve rather than a sprite.
const heart = range(86).map((i) => {
  const angle = (i / 86) * Math.PI * 2;
  return {
    dx: Math.sin(angle) ** 3,
    dy:
      (-13 * Math.cos(angle) + 5 * Math.cos(2 * angle) + 2 * Math.cos(3 * angle) + Math.cos(4 * angle) - 2) /
      16,
    ring: 0,
    life: 0.8 + Math.random() * 0.2,
    seed: Math.random() * 20,
  };
});

function glow(ctx: CanvasRenderingContext2D, x: number, y: number, radius: number, color: string) {
  const light = ctx.createRadialGradient(x, y, 0, x, y, radius);
  light.addColorStop(0, color);
  light.addColorStop(1, color + '00');
  ctx.fillStyle = light;
  ctx.fillRect(x - radius, y - radius, radius * 2, radius * 2);
}

function paintBurst(ctx: CanvasRenderingContext2D, burst: IBurst, age: number) {
  const { width, height } = ctx.canvas;
  const x = Math.round(burst.x * width);
  const y = Math.round(burst.y * height);
  const radius = burst.radius * Math.min(width * 0.65, height);
  const [base, bright, white] = burst.palette;

  if (age < 0) {
    const progress = Math.max(0, 1 + age / climb);
    const top = y + (height * 0.79 - y) * (1 - progress) ** 1.7;
    ctx.globalAlpha = progress;
    glow(ctx, x, top, 5, white);
    for (const i of tail) {
      ctx.globalAlpha = (1 - i / tail.length) * progress;
      ctx.fillStyle = i === 0 ? white : bright;
      ctx.fillRect(x + Math.sin(i) * 0.7, top + (i * i) / 5, i === 0 ? 2 : 1, 2);
    }
    return;
  }

  const t = age / duration;
  const spread = 1 - Math.exp(-7.2 * t);
  const fade = 1 - t;
  ctx.globalAlpha = fade * 0.28;
  glow(ctx, x, y, radius * (spread + 0.35), base);
  ctx.globalAlpha = Math.max(0, 0.88 - t * 3.5);
  glow(ctx, x, y, radius * 0.35, white);

  // Trace the spark's trajectory over the last half of its life. The earlier
  // segment follows the original heading while the tip bends down under gravity.
  const head = radius * spread;
  const start = t - Math.min(t * 0.93, burst.heart ? 0.16 : 0.54);
  const root = radius * (1 - Math.exp(-7.2 * start));
  const size = Math.min(1.42, Math.max(0.78, radius / 155));
  ctx.lineWidth = size;
  for (const ray of burst.heart ? heart : rings) {
    if (t >= ray.life) continue;
    const alpha = Math.min(1, (ray.life - t) * 3, 0.15 + spread * 1.4);
    const flicker = Math.sin(ray.seed + age * 0.019);
    const gravity = radius * (burst.heart ? 0.3 : ray.life);
    const tipX = x + ray.dx * head;
    const tipY = y + ray.dy * head + gravity * t * t;
    const rootY = y + ray.dy * root + gravity * start * start;
    const bend = gravity * (t * t - start * start);
    ctx.beginPath();
    ctx.moveTo(x + ray.dx * root, rootY);
    ctx.quadraticCurveTo(tipX, tipY - bend, tipX, tipY);
    ctx.strokeStyle = ray.ring === 1 ? bright : base;
    ctx.globalAlpha = alpha * (0.4 + 0.17 * flicker);
    ctx.stroke();
    ctx.globalAlpha = alpha * (0.62 + 0.35 * flicker);
    ctx.fillStyle = white;
    ctx.fillRect(tipX - size, tipY - size, size * 2, size * 2);
    if (flicker > 0.7) glow(ctx, tipX, tipY, size * 3.7, bright);
  }
}

function meteor(ctx: CanvasRenderingContext2D, elapsed: number) {
  const t = (elapsed % 7600) / 1150;
  if (t >= 1) return;
  const { width, height } = ctx.canvas;
  const x = width * (0.68 - 0.37 * t);
  const y = height * (0.015 + t * 0.19);
  const length = Math.min(86, width * 0.15);
  for (const i of range(Math.floor(length))) {
    ctx.globalAlpha = (1 - i / length) * Math.sin(t * Math.PI);
    ctx.fillStyle = i < 5 ? '#ffffe3' : '#a5cff1';
    ctx.fillRect(Math.round(x + i), Math.round(y - i * 0.43), 1, i < 3 ? 2 : 1);
  }
  ctx.globalAlpha = Math.sin(t * Math.PI);
  glow(ctx, x, y, 5, '#fff2c8');
}

const confetti = range(115).map((i) => ({
  x: Math.random(),
  offset: Math.random() * 5800,
  duration: 3600 + Math.random() * 2400,
  color: colors[i % colors.length]?.[1] ?? '#fff',
}));

function rain(ctx: CanvasRenderingContext2D, elapsed: number) {
  const { width, height } = ctx.canvas;
  for (const piece of confetti) {
    const t = ((elapsed + piece.offset) % piece.duration) / piece.duration;
    const sway = Math.sin(t * 16 + piece.offset);
    const flip = Math.cos(t * 30 + piece.offset);
    const x = Math.round(piece.x * width + sway * 22);
    const y = Math.round(t * height);
    ctx.globalAlpha = 0.9 * (1 - t ** 3);
    ctx.fillStyle = piece.color;
    ctx.fillRect(x, y, flip < 0 ? 1 : 3, Math.round(5 * flip));
  }
}

export function createCanvasSky(): ISky {
  const canvas = document.createElement('canvas');
  canvas.dataset.renderer = 'canvas';
  const ctx = canvas.getContext('2d');
  const stars = range(70).map(() => ({
    x: Math.random(),
    y: Math.random() * 0.66,
    phase: Math.random() * 8,
  }));

  return {
    canvas,
    resize(width, height) {
      const scale = Math.min(devicePixelRatio, 1.65, 1750 / width);
      canvas.width = Math.round(width * scale);
      canvas.height = Math.round(height * scale);
      if (ctx) ctx.globalCompositeOperation = 'lighter';
    },
    paint(elapsed, bursts, celebrating) {
      if (!ctx) return;
      const { width, height } = canvas;
      ctx.clearRect(0, 0, width, height);
      for (const star of stars) {
        const twinkle = Math.sin(star.phase + elapsed * 0.002);
        const x = Math.round(star.x * width);
        const y = Math.round(star.y * height);
        ctx.globalAlpha = 0.5 + 0.44 * twinkle;
        ctx.fillStyle = '#fff7e4';
        ctx.fillRect(x, y, 1, 1);
        if (twinkle > 0.93) {
          ctx.globalAlpha = (twinkle - 0.93) * 6;
          ctx.fillRect(x - 2, y, 5, 1);
          ctx.fillRect(x, y - 2, 1, 5);
        }
      }
      if (elapsed > 0) meteor(ctx, elapsed);

      for (const burst of bursts) paintBurst(ctx, burst, elapsed - burst.start);
      if (celebrating && elapsed > 0) rain(ctx, elapsed);
    },
    dispose() {
      canvas.remove();
    },
  };
}
