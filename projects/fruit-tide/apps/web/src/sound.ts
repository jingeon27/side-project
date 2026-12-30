const setting = 'fruit-tide:sound';
type TEffect = 'pick' | 'clear' | 'burst' | 'shuffle' | 'win' | 'lose' | 'tap';

function soundEnabled() {
  try {
    return localStorage.getItem(setting) !== 'off';
  } catch {
    return true;
  }
}

// A short upward pitch bend gives each touch a bubble-like attack.
function pop(output: GainNode, start: number, from: number, to: number, duration: number, volume: number) {
  const oscillator = output.context.createOscillator();
  const envelope = output.context.createGain();
  oscillator.frequency.setValueAtTime(from, start);
  oscillator.frequency.exponentialRampToValueAtTime(to, start + duration * 0.68);
  envelope.gain.setValueAtTime(0, start);
  envelope.gain.linearRampToValueAtTime(volume, start + 0.006);
  envelope.gain.exponentialRampToValueAtTime(0.0001, start + duration);
  oscillator.connect(envelope).connect(output);
  oscillator.start(start);
  oscillator.stop(start + duration);
}

const effects = {
  pick(output, time, size) {
    const pitch = 365 + Math.min(size, 15) * 36;
    pop(output, time, pitch, pitch * 2.1, 0.106, 0.105);
  },
  clear(output, time, size) {
    pop(output, time, 245, 86, 0.18, 0.14);
    Array.from({ length: Math.min(7, size) }, (_, i) => {
      pop(output, time + i * 0.027, 445 + i * 55, 1060 + i * 85, 0.082, 0.072);
    });
  },
  burst(output, time) {
    pop(output, time, 238, 61, 0.36, 0.18);
    Array.from({ length: 12 }, (_, i) => {
      const pitch = 490 + Math.sin(i * 2.4) * 228;
      pop(output, time + i * 0.023, pitch, pitch * 3, 0.13, 0.065);
    });
  },
  shuffle(output, time) {
    pop(output, time, 945, 220, 0.22, 0.08);
    pop(output, time + 0.13, 231, 1230, 0.24, 0.086);
  },
  win(output, time) {
    Array.from({ length: 10 }, (_, i) => {
      const pitch = 420 + i * 87;
      pop(output, time + 0.006 * i ** 2, pitch, pitch * 1.8, 0.24, 0.064);
    });
  },
  lose(output, time) {
    pop(output, time, 400, 220, 0.22, 0.08);
    pop(output, time + 0.15, 285, 99, 0.42, 0.09);
  },
  tap(output, time) {
    pop(output, time, 540, 245, 0.07, 0.08);
  },
} satisfies Record<TEffect, (output: GainNode, time: number, size: number) => void>;

export class GameSound {
  private active = soundEnabled();
  private paused = false;
  private context?: AudioContext;
  private output?: GainNode;
  private readonly loading = new AbortController();

  get enabled() {
    return this.active;
  }

  unlock() {
    if (!this.active || this.paused || this.loading.signal.aborted || !window.AudioContext) return;
    if (!this.context) {
      try {
        this.context = new AudioContext();
      } catch {
        // The browser may have reached its hardware context limit.
        return;
      }
      void this.startMusic(this.context);
    }
    if (!this.output) {
      this.output = this.context.createGain();
      this.output.connect(this.context.destination);
    }
    void this.context.resume().catch(() => {});
  }

  toggle() {
    this.active = !this.active;
    this.syncPlayback();
    try {
      localStorage.setItem(setting, this.active ? 'on' : 'off');
    } catch {
      // Private browsing can make this a session-only setting.
    }
  }

  setPaused(paused: boolean) {
    this.paused = paused;
    if (this.context) this.syncPlayback();
  }

  play(effect: TEffect, size = 3) {
    if (this.output) effects[effect](this.output, this.output.context.currentTime, size);
  }

  dispose() {
    this.loading.abort();
    this.output?.disconnect();
    this.output = undefined;
    void this.context?.close().catch(() => {});
    this.context = undefined;
  }

  private syncPlayback() {
    if (this.active && !this.paused) return this.unlock();
    // Detach short effects so resuming the music cannot replay stale taps.
    this.output?.disconnect();
    this.output = undefined;
    void this.context?.suspend().catch(() => {});
  }

  private async startMusic(context: AudioContext) {
    try {
      const response = await fetch(`${import.meta.env.BASE_URL}sound/island.mp3`, {
        signal: this.loading.signal,
      });
      if (!response.ok) return;
      const buffer = await context.decodeAudioData(await response.arrayBuffer());
      if (this.loading.signal.aborted) return;
      const music = context.createBufferSource();
      const volume = context.createGain();
      volume.gain.setValueAtTime(0, context.currentTime);
      volume.gain.linearRampToValueAtTime(0.22, context.currentTime + 0.6);
      music.buffer = buffer;
      music.loop = true;
      // WebKit can retain MP3 encoder padding after this 16-bar loop.
      music.loopEnd = Math.min(40, buffer.duration);
      music.connect(volume).connect(context.destination);
      music.start();
    } catch {
      // Offline, interrupted and unsupported audio must not stop the puzzle.
    }
  }
}
