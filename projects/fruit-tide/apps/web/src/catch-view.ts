import { CATCH_MS, CatchRound, INPUT_MS, type ICatchEvent, type IDrop, type TCatchAction } from './catch';

const RIM = 806;
const EDGE = 1000;
const sprites = {
  apple: '/art/apple.webp',
  berry: '/art/berry.webp',
  blue: '/art/blue.webp',
  grapes: '/art/grapes.webp',
  lemon: '/art/lemon.webp',
  star: '/art/star.webp',
  urchin: '/art/urchin.webp',
  basket: '/art/basket.webp',
  lagoon: '/art/lagoon.webp',
} satisfies Record<IDrop['kind'] | 'basket' | 'lagoon', string>;

const readyDrops = [
  ['berry', 185, 176],
  ['star', 530, 145],
  ['grapes', 828, 251],
  ['apple', 382, 367],
  ['urchin', 678, 510],
  ['lemon', 172, 611],
  ['blue', 855, 680],
] as const;

function glint(ctx: CanvasRenderingContext2D, x: number, y: number, size: number) {
  ctx.beginPath();
  ctx.moveTo(x, y - size);
  ctx.quadraticCurveTo(x + 1, y - 1, x + size * 0.76, y);
  ctx.quadraticCurveTo(x + 1, y + 1, x, y + size);
  ctx.quadraticCurveTo(x - 1, y + 1, x - size * 0.76, y);
  ctx.quadraticCurveTo(x - 1, y - 1, x, y - size);
  ctx.fill();
}

function ellipse(ctx: CanvasRenderingContext2D, x: number, y: number, rx: number, ry: number) {
  ctx.beginPath();
  ctx.ellipse(x, y, rx, ry, 0, 0, 2 * Math.PI);
  ctx.fill();
}

function drawObject(
  ctx: CanvasRenderingContext2D,
  image: HTMLImageElement,
  x: number,
  y: number,
  width: number,
  height: number,
  angle = 0,
) {
  if (!image.naturalWidth) return;
  const scale = Math.min(width / image.naturalWidth, height / image.naturalHeight);
  const w = image.naturalWidth * scale;
  const h = image.naturalHeight * scale;
  ctx.save();
  ctx.translate(x, y);
  ctx.rotate(angle);
  ctx.shadowColor = 'rgba(23,49,74,.36)';
  ctx.shadowBlur = 9;
  ctx.shadowOffsetY = 9;
  ctx.drawImage(image, -w / 2, -h / 2, w, h);
  ctx.restore();
}

type TEffect = (effect: 'pick' | 'burst' | 'lose', size: number) => void;

export class CatchView {
  readonly actions: TCatchAction[] = [];
  private readonly context: CanvasRenderingContext2D;
  private readonly images = new Map<keyof typeof sprites, HTMLImageElement>();
  private readonly reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
  private readonly controller = new AbortController();
  private readonly keys = new Set<string>();
  private round = new CatchRound(0);
  private active = false;
  private ready = true;
  private elapsed = 0;
  private pointer?: { id: number; surface: HTMLElement };
  private desired?: number;
  private impacts: ICatchEvent[] = [];

  constructor(
    canvas: HTMLCanvasElement,
    private readonly onEffect: TEffect,
    pad?: HTMLElement,
  ) {
    canvas.width = EDGE;
    canvas.height = EDGE;
    const context = canvas.getContext('2d', { alpha: false });
    if (!context) throw new Error('Canvas 2D is unavailable.');
    this.context = context;
    const options = { signal: this.controller.signal };
    for (const key of Object.keys(sprites) as (keyof typeof sprites)[]) {
      const image = new Image();
      this.images.set(key, image);
      image.addEventListener('load', () => this.draw(), { ...options, once: true });
      image.src = sprites[key];
    }
    for (const surface of [canvas, pad]) {
      if (!surface) continue;
      const aim = (event: PointerEvent) => {
        const rect = surface.getBoundingClientRect();
        if (rect.width <= 0) return;
        this.desired = Math.round(Math.max(0, Math.min(1, (event.clientX - rect.left) / rect.width)) * EDGE);
      };
      surface.addEventListener(
        'pointerdown',
        (event) => {
          if (!this.active || this.pointer || event.button !== 0 || !event.isPrimary) return;
          event.preventDefault();
          this.pointer = { id: event.pointerId, surface };
          surface.setPointerCapture(event.pointerId);
          aim(event);
        },
        options,
      );
      surface.addEventListener(
        'pointermove',
        (event) => {
          if (this.pointer?.id === event.pointerId) aim(event);
        },
        options,
      );
      surface.addEventListener(
        'pointerup',
        (event) => {
          if (this.pointer?.id !== event.pointerId) return;
          aim(event);
          this.pointer = undefined;
        },
        options,
      );
      const release = (event: PointerEvent) => {
        if (this.pointer?.id === event.pointerId) this.pointer = undefined;
      };
      surface.addEventListener('pointercancel', release, options);
      surface.addEventListener('lostpointercapture', release, options);
    }
    window.addEventListener(
      'keydown',
      (event) => {
        if (!this.active || (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight')) return;
        event.preventDefault();
        this.keys.add(event.key);
      },
      options,
    );
    window.addEventListener('keyup', (event) => this.keys.delete(event.key), options);
    window.addEventListener('blur', () => this.clearInput(), options);
  }

  private clearInput() {
    if (this.pointer && this.pointer.surface.hasPointerCapture(this.pointer.id)) {
      this.pointer.surface.releasePointerCapture(this.pointer.id);
    }
    this.pointer = undefined;
    this.keys.clear();
  }

  setActive(active: boolean) {
    this.active = active && !this.controller.signal.aborted;
    if (!this.active) this.clearInput();
  }

  prepare(seed: number) {
    this.setActive(false);
    this.round = new CatchRound(seed);
    this.elapsed = 0;
    this.actions.length = 0;
    this.desired = undefined;
    this.impacts = [];
    this.ready = true;
    this.draw();
  }

  private record(at: number) {
    const direction = Number(this.keys.has('ArrowRight')) - Number(this.keys.has('ArrowLeft'));
    if (direction && !this.pointer) {
      const change = direction * Math.min(64, at - this.elapsed) * 1.8;
      this.desired = Math.max(0, Math.min(EDGE, (this.desired ?? this.round.x) + change));
    }
    const previous = this.actions.at(-1);
    if (this.desired === undefined || (previous && at - previous.at < INPUT_MS)) return;
    const x = Math.round(this.desired);
    if (x !== previous?.x) this.actions.push({ x, at });
  }

  frame(elapsedMs: number) {
    const at = Math.max(this.elapsed, Math.min(CATCH_MS, Math.floor(elapsedMs)));
    this.ready = false;
    if (this.active && at < CATCH_MS) this.record(at);
    this.elapsed = at;
    this.impacts = this.impacts.filter(({ drop }) => at - drop.at < 620);
    this.round.advance(at, this.actions, (event) => {
      if (at - event.drop.at > 500) return;
      this.impacts.push(event);
      if (!event.caught) return;
      if (event.drop.kind === 'urchin') return this.onEffect('lose', 0);
      this.onEffect(event.drop.kind === 'star' ? 'burst' : 'pick', this.round.combo);
    });
    this.draw();
    return {
      score: this.round.score,
      combo: this.round.combo,
      bestCombo: this.round.bestCombo,
      basketX: this.round.x,
    };
  }

  dispose() {
    this.setActive(false);
    this.controller.abort();
  }

  private draw() {
    const ctx = this.context;
    const lagoon = this.images.get('lagoon');
    if (lagoon?.naturalWidth) ctx.drawImage(lagoon, 0, 0, EDGE, EDGE);
    if (!lagoon?.naturalWidth) {
      ctx.fillStyle = '#53c7ea';
      ctx.fillRect(0, 0, EDGE, EDGE);
    }
    const time = this.reduced.matches ? 0 : this.elapsed;
    ctx.fillStyle = 'rgba(255,255,231,.9)';
    for (const i of [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11]) {
      const size = 3 + 13 * Math.max(0, Math.sin(time * 0.004 + i * 4.97)) ** 3;
      glint(ctx, (49 + 257 * i) % EDGE, 505 + ((139 * i) % 300), size);
    }
    if (this.ready) {
      for (const [kind, x, y] of readyDrops) this.drawDrop(kind, x, y, 0.12 * Math.cos(x));
    }
    if (!this.ready) {
      for (const drop of this.round.drops) {
        const remaining = drop.at - this.elapsed;
        if (remaining <= 0) continue;
        if (remaining > drop.travel) break;
        const phase = 1 - remaining / drop.travel;
        const y = -86 + (RIM + 86) * phase * (0.54 + 0.46 * phase);
        const drift = drop.drift * Math.sin(phase * Math.PI);
        const x = Math.max(78, Math.min(922, drop.x + drift));
        const tilt = 0.32 * Math.sin(time * 0.004 + drop.x);
        this.drawDrop(drop.kind, x, y, tilt);
      }
    }
    this.drawBasket();
    for (const event of this.impacts) this.drawImpact(event);
  }

  private drawDrop(kind: IDrop['kind'], x: number, y: number, tilt: number) {
    const image = this.images.get(kind);
    if (!image) return;
    const ctx = this.context;
    const star = kind === 'star';
    const hazard = kind === 'urchin';
    const size = kind === 'blue' ? 111 : 131;
    const pulse = this.reduced.matches ? 0 : Math.sin(this.elapsed * 0.012);
    if (star || hazard) {
      const radius = 91 + pulse * 5;
      const glow = ctx.createRadialGradient(x, y, 24, x, y, radius);
      glow.addColorStop(0, star ? '#ffef5a' : '#ff4437');
      glow.addColorStop(0.7, star ? '#fff294bd' : '#ff513e90');
      glow.addColorStop(1, star ? '#fff29400' : '#ff513e00');
      ctx.fillStyle = glow;
      ellipse(ctx, x, y, radius, radius);
    }
    if (!this.reduced.matches && !this.ready) {
      ctx.fillStyle = 'rgba(255,255,255,.48)';
      ellipse(ctx, x - 16, y - 65, 4, 23);
      ellipse(ctx, x + 17, y - 85, 3, 14);
    }
    drawObject(ctx, image, x, y, size, size, tilt);
    if (star) {
      ctx.fillStyle = '#fffef0';
      glint(ctx, x - 60, y - 20, 18 + 5 * pulse);
      glint(ctx, x + 55, y + 41, 13 - 5 * pulse);
    }
  }

  private drawBasket() {
    const ctx = this.context;
    const x = this.round.x;
    const basket = this.images.get('basket');
    const contact = this.impacts.at(-1);
    const elapsed = contact ? this.elapsed - contact.drop.at : 500;
    const squash =
      contact?.caught && !this.reduced.matches ? Math.sin(Math.PI * Math.min(1, elapsed / 230)) : 0;
    ctx.fillStyle = '#473b3f4a';
    ellipse(ctx, x, 954, 111, 17);
    ctx.fillStyle = '#ffffec94';
    ellipse(ctx, x, 964, 80, 5);
    if (basket)
      drawObject(
        ctx,
        basket,
        x,
        869 + 8 * squash,
        258 + 15 * squash,
        205 - 16 * squash,
        this.reduced.matches ? 0 : this.round.velocity * 0.003,
      );
  }

  private drawImpact({ drop, points, caught }: ICatchEvent) {
    const ctx = this.context;
    const phase = Math.min(1, (this.elapsed - drop.at) / 580);
    const y = RIM;
    const x = drop.x;
    if (!caught) {
      if (this.reduced.matches) return;
      const sprite = this.images.get(drop.kind);
      if (!sprite) return;
      ctx.globalAlpha = Math.max(0, 1 - phase * 2.6);
      drawObject(ctx, sprite, x, y + 625 * phase, 118, 118, phase);
      ctx.globalAlpha = 1;
      return;
    }
    const hurt = drop.kind === 'urchin';
    ctx.save();
    ctx.globalAlpha = Math.min(1, (1 - phase) * 2.8);
    if (!this.reduced.matches) {
      ctx.strokeStyle = hurt ? '#ff5439' : '#fffabb';
      ctx.lineWidth = 7 * (1 - phase);
      ctx.beginPath();
      ctx.arc(x, y, 24 + 108 * phase, 0, Math.PI * 2);
      ctx.stroke();
      for (const i of [0, 1, 2, 3, 4, 5, 6, 7, 8, 9]) {
        const angle = 2.4 * i;
        const distance = 32 + phase * (86 + i * 5);
        ctx.fillStyle = i % 2 ? '#ffffef' : ctx.strokeStyle;
        glint(
          ctx,
          x + Math.cos(angle) * distance,
          y + Math.sin(angle) * distance - 150 * phase * (1 - phase),
          19 * (1 - phase),
        );
      }
    }
    const text = points === 0 ? '!' : (hurt ? '−' : '+') + Math.abs(points);
    ctx.textAlign = 'center';
    ctx.lineJoin = 'round';
    ctx.lineWidth = 14;
    ctx.font = '1000 67px Nunito, sans-serif';
    ctx.strokeStyle = hurt ? '#8b1835' : '#7a3808';
    ctx.fillStyle = hurt ? '#ffddb6' : '#fff584';
    const height = this.reduced.matches ? y - 70 : y - 42 - 130 * phase;
    ctx.strokeText(text, x, height);
    ctx.fillText(text, x, height);
    ctx.restore();
  }
}
