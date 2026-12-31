import { choreography, colors, duration, type IBurst, type ISky } from './sky/bursts';
import { createCanvasSky } from './sky/canvas-sky';
import type { SoundEffects } from './sound';

// Own one animation clock and one audio timeline. Changing renderers never replays a launch.
export class Fireworks {
  private readonly motion = matchMedia('(prefers-reduced-motion: reduce)');
  private readonly resize = new ResizeObserver(() => this.fit());
  private readonly bursts: IBurst[] = [];
  private sky: ISky = createCanvasSky();
  private celebrating = false;
  private finalSeconds = 0;
  private start = performance.now();
  private last = -1;
  private frame = 0;
  private taps = 0;
  private disposed = false;

  constructor(
    private readonly host: HTMLButtonElement,
    private readonly dial: HTMLDivElement,
    private readonly sound: SoundEffects,
  ) {
    host.append(this.sky.canvas);
    this.resize.observe(host);
    this.resize.observe(dial);
    this.motion.addEventListener('change', this.configure);
    void this.configure();
  }

  dispose() {
    this.disposed = true;
    this.resize.disconnect();
    this.motion.removeEventListener('change', this.configure);
    cancelAnimationFrame(this.frame);
    this.sky.dispose();
  }

  setCountdown(seconds: number) {
    this.finalSeconds = seconds <= 10 ? seconds : 0;
    const celebrating = seconds === 0;
    if (celebrating === this.celebrating) return;
    this.celebrating = celebrating;
    this.start = performance.now();
    this.bursts.length = 0;
    if (celebrating) this.sound.boom();
    this.fit();
  }

  launch(x: number, y: number) {
    const heart = this.taps % 3 === 0;
    this.taps += 1;
    const palette = heart ? colors[0] : (colors[Math.floor(Math.random() * colors.length)] ?? colors[0]);
    this.bursts.push({
      x,
      y,
      palette,
      heart,
      start: performance.now() - this.start,
      radius: 0.15 + Math.random() * 0.1,
    });
    if (this.bursts.length > 10) this.bursts.shift();
    this.sound.boom();
    if (this.motion.matches) this.fit();
  }

  private switchTo(sky: ISky) {
    this.sky.dispose();
    this.sky = sky;
    this.host.append(sky.canvas);
    this.fit();
  }

  private readonly fallback = () => {
    if (!this.disposed && this.sky.canvas.dataset.renderer === 'three') this.switchTo(createCanvasSky());
  };

  private readonly configure = async () => {
    if (this.motion.matches && this.sky.canvas.dataset.renderer === 'three') {
      this.fallback();
      return;
    }
    this.fit();
    if (this.motion.matches) return;
    try {
      const { createThreeSky } = await import('./sky/three-sky');
      if (this.disposed || this.motion.matches || this.sky.canvas.dataset.renderer === 'three') return;
      const three = createThreeSky(this.fallback);
      if (three) this.switchTo(three);
    } catch (error) {
      console.warn('3D 효과를 불러오지 못해 기본 불꽃을 표시합니다.', error);
      this.fallback();
    }
  };

  private fit() {
    const { clientWidth, clientHeight } = this.host;
    if (!clientWidth || !clientHeight) return;
    const face = this.dial.getBoundingClientRect();
    const axis = (face.top + face.height / 2 - this.host.getBoundingClientRect().top) / clientHeight;
    this.sky.resize(clientWidth, clientHeight, face.width / clientHeight, axis);
    cancelAnimationFrame(this.frame);
    this.last = -1;
    this.paint(performance.now());
  }

  private readonly paint = (now: number) => {
    const reduced = this.motion.matches;
    if (!reduced || this.bursts.length) this.frame = requestAnimationFrame(this.paint);
    if (this.last >= 0 && now - this.last < 1000 / 60 - 1) return;
    const age = now - this.start;
    const elapsed = reduced ? 0 : age;
    const bursts = choreography(
      elapsed,
      this.host.clientWidth / this.host.clientHeight <= 0.9,
      this.celebrating,
    );
    if (
      !reduced &&
      this.last >= 0 &&
      now - this.last < 200 &&
      bursts.some((b) => b.start <= elapsed && b.start > this.last - this.start)
    ) {
      this.sound.boom();
    }
    while (this.bursts[0] && age - this.bursts[0].start >= duration) this.bursts.shift();
    for (const burst of this.bursts) bursts.push(reduced ? { ...burst, start: -590 } : burst);
    this.sky.paint(elapsed, bursts, this.celebrating, this.finalSeconds);
    this.last = now;
  };
}
